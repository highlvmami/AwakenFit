using AwakenFit.Application.Auditing;
using AwakenFit.Application.Combat;
using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Profiles;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Social;
using AwakenFit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Social;

public interface ISocialService
{
    Task<IReadOnlyList<UserCardDto>> SearchAsync(string query, CancellationToken ct = default);
    Task<FriendsDto> GetFriendsAsync(CancellationToken ct = default);
    Task<FriendsDto> RequestAsync(FriendRequestBody body, CancellationToken ct = default);
    Task<FriendsDto> AcceptAsync(Guid requestId, CancellationToken ct = default);
    /// <summary>Declines an incoming request, cancels an outgoing one or removes a friend.</summary>
    Task<FriendsDto> RemoveAsync(Guid userId, CancellationToken ct = default);
    Task<FriendsDto> BlockAsync(Guid userId, CancellationToken ct = default);
    Task<FriendsDto> UnblockAsync(Guid userId, CancellationToken ct = default);
    Task<PublicProfileDto> GetProfileAsync(string userName, CancellationToken ct = default);
    Task<CompareDto> CompareAsync(string userName, CancellationToken ct = default);
    Task<InviteDto> GetInviteAsync(CancellationToken ct = default);
    Task<InviteLookupDto?> LookupInviteAsync(string code, CancellationToken ct = default);
    Task<PrivacyDto> GetPrivacyAsync(CancellationToken ct = default);
    Task<PrivacyDto> UpdatePrivacyAsync(PrivacyUpdate request, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, UserCardDto>> CardsAsync(Guid viewer, IEnumerable<Guid> ids, CancellationToken ct = default);
    /// <summary>L7 — pays invite rewards whose invitee reached the level. Returns how many invites were settled.</summary>
    Task<int> SettleInvitesAsync(Guid? onlyFor = null, CancellationToken ct = default);
}

/// <summary>D1 friends and blocks, profile links (/u/name), L1 comparison, L7 invites and L8 presence.</summary>
public sealed class SocialService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    IUserDirectory users,
    ISystemSettingsService settings,
    IFriendGraph graph,
    IPresenceTracker presence,
    IProgressionService progression,
    IProfileService profiles,
    ICombatBonusService combat,
    INotifier notifier,
    IRealtime realtime) : ISocialService
{
    public const int SearchMinChars = 2;
    public const int SearchTake = 20;

    public async Task<IReadOnlyList<UserCardDto>> SearchAsync(string query, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var q = (query ?? "").Trim();
        if (q.Length < SearchMinChars) return [];
        var found = await users.SearchAsync(q, SearchTake + 5, ct);
        // Blocked people (either way) do not find each other.
        var hidden = await db.UserBlocks.AsNoTracking().Where(b => b.BlockerId == me || b.BlockedId == me)
            .Select(b => b.BlockerId == me ? b.BlockedId : b.BlockerId).ToListAsync(ct);
        var ids = found.Where(u => u.Id != me && !hidden.Contains(u.Id)).Take(SearchTake).Select(u => u.Id).ToList();
        var cards = await CardsAsync(me, ids, ct);
        return ids.Where(cards.ContainsKey).Select(id => cards[id]).ToList();
    }

    public Task<FriendsDto> GetFriendsAsync(CancellationToken ct = default) => BuildFriendsAsync(user.RequireUserId(), ct);

    public async Task<FriendsDto> RequestAsync(FriendRequestBody body, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var target = body.UserId is { } id ? await users.GetAsync(id, ct)
            : !string.IsNullOrWhiteSpace(body.UserName) ? await users.FindByUserNameAsync(body.UserName, ct) : null;
        if (target is null || target.Id == me) throw target is null ? new NotFoundException("User not found") : new DomainException("You cannot add yourself", "FRIEND_SELF");
        if (await db.UserBlocks.AnyAsync(b => b.BlockerId == me && b.BlockedId == target.Id, ct))
            throw new DomainException("Unblock this user first", "FRIEND_BLOCKED_BY_YOU");
        // Being blocked looks the same as a missing user, so blocks cannot be probed.
        if (await db.UserBlocks.AnyAsync(b => b.BlockerId == target.Id && b.BlockedId == me, ct)) throw new NotFoundException("User not found");

        var s = await settings.GetSocialAsync(ct);
        var (low, high) = Friendship.Pair(me, target.Id);
        var existing = await db.Friendships.FirstOrDefaultAsync(f => f.UserLow == low && f.UserHigh == high, ct);
        if (existing is not null)
        {
            if (existing.Status == FriendshipStatus.Accepted) throw new DomainException("Already friends", "FRIEND_EXISTS");
            if (existing.RequesterId == me) throw new DomainException("Request already sent", "FRIEND_PENDING");
            // They already asked me: sending a request back accepts it.
            return await AcceptAsync(existing.Id, ct);
        }
        if (await CountFriendsAsync(me, ct) >= s.MaxFriends) throw new DomainException("Friend list is full", "FRIEND_LIMIT");
        if (await db.Friendships.CountAsync(f => f.RequesterId == me && f.Status == FriendshipStatus.Pending, ct) >= s.MaxPendingRequests)
            throw new DomainException("Too many open requests", "FRIEND_PENDING_LIMIT");

        var request = Friendship.Request(me, target.Id, clock.UtcNow);
        db.Friendships.Add(request);
        await db.SaveChangesAsync(ct);
        var meName = user.UserName ?? (await users.GetAsync(me, ct))?.UserName ?? "?";
        await notifier.NotifyAsync(target.Id, NotificationTypes.FriendRequest, new Dictionary<string, string> { ["user"] = meName },
            "/friends", $"friend-request:{request.Id}", ct);
        await realtime.ToUserAsync(target.Id, RealtimeEvents.Friends, new { kind = "request" }, ct);
        return await BuildFriendsAsync(me, ct);
    }

    public async Task<FriendsDto> AcceptAsync(Guid requestId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var f = await db.Friendships.FirstOrDefaultAsync(x => x.Id == requestId && x.AddresseeId == me, ct) ?? throw new NotFoundException("Request not found");
        var s = await settings.GetSocialAsync(ct);
        if (f.Status == FriendshipStatus.Pending && await CountFriendsAsync(me, ct) >= s.MaxFriends)
            throw new DomainException("Friend list is full", "FRIEND_LIMIT");
        f.Accept(me, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        var meName = user.UserName ?? (await users.GetAsync(me, ct))?.UserName ?? "?";
        await notifier.NotifyAsync(f.RequesterId, NotificationTypes.FriendAccepted, new Dictionary<string, string> { ["user"] = meName },
            $"/u/{meName}", $"friend-accepted:{f.Id}", ct);
        await realtime.ToUserAsync(f.RequesterId, RealtimeEvents.Friends, new { kind = "accepted" }, ct);
        return await BuildFriendsAsync(me, ct);
    }

    public async Task<FriendsDto> RemoveAsync(Guid userId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var (low, high) = Friendship.Pair(me, userId);
        var f = await db.Friendships.FirstOrDefaultAsync(x => x.UserLow == low && x.UserHigh == high, ct) ?? throw new NotFoundException("Not friends");
        db.Friendships.Remove(f);
        await db.SaveChangesAsync(ct);
        await realtime.ToUserAsync(userId, RealtimeEvents.Friends, new { kind = "removed" }, ct);
        return await BuildFriendsAsync(me, ct);
    }

    public async Task<FriendsDto> BlockAsync(Guid userId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        if (await users.GetAsync(userId, ct) is null) throw new NotFoundException("User not found");
        if (!await db.UserBlocks.AnyAsync(b => b.BlockerId == me && b.BlockedId == userId, ct))
            db.UserBlocks.Add(UserBlock.Create(me, userId, clock.UtcNow));
        // A block ends the friendship and any open request.
        var (low, high) = Friendship.Pair(me, userId);
        var f = await db.Friendships.FirstOrDefaultAsync(x => x.UserLow == low && x.UserHigh == high, ct);
        if (f is not null) db.Friendships.Remove(f);
        await db.SaveChangesAsync(ct);
        return await BuildFriendsAsync(me, ct);
    }

    public async Task<FriendsDto> UnblockAsync(Guid userId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var b = await db.UserBlocks.FirstOrDefaultAsync(x => x.BlockerId == me && x.BlockedId == userId, ct);
        if (b is not null)
        {
            db.UserBlocks.Remove(b);
            await db.SaveChangesAsync(ct);
        }
        return await BuildFriendsAsync(me, ct);
    }

    public async Task<PublicProfileDto> GetProfileAsync(string userName, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var target = await users.FindByUserNameAsync(userName, ct) ?? throw new NotFoundException("User not found");
        var admin = user.IsInRole(Roles.Admin);
        if (target.Id != me && !admin && await db.UserBlocks.AnyAsync(b => b.BlockerId == target.Id && b.BlockedId == me, ct))
            throw new NotFoundException("User not found");
        var card = (await CardsAsync(me, [target.Id], ct))[target.Id];
        var profile = await db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == target.Id, ct);
        var visibility = profile?.Visibility ?? ProfileVisibility.Friends;
        var visible = card.Relation != Relations.Blocked && await graph.CanViewProfileAsync(me, target.Id, admin, ct);
        var requestId = card.Relation == Relations.Incoming
            ? await db.Friendships.Where(f => f.RequesterId == target.Id && f.AddresseeId == me).Select(f => (Guid?)f.Id).FirstOrDefaultAsync(ct)
            : null;
        if (!visible)
            return new PublicProfileDto(card, false, visibility, null, [], target.CreatedAt, null, null, 0, false, requestId);

        var p = await profiles.GetForUserAsync(target.Id, ct);
        var prog = await progression.GetForUserAsync(target.Id, ct);
        var records = (await progression.GetRecordsForUserAsync(target.Id, ct)).Count;
        return new PublicProfileDto(card, true, visibility, p.Bio, p.FavoriteSportIds, p.JoinedAt, p.Highlights, prog.Stats, records,
            card.Relation == Relations.Friend, requestId);
    }

    public async Task<CompareDto> CompareAsync(string userName, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var target = await users.FindByUserNameAsync(userName, ct) ?? throw new NotFoundException("User not found");
        if (target.Id == me) throw new DomainException("Pick someone else to compare with", "COMPARE_SELF");
        if (!await graph.CanViewProfileAsync(me, target.Id, user.IsInRole(Roles.Admin), ct))
            throw new ForbiddenAppException("PROFILE_PRIVATE", "This profile is not visible to you");
        var cards = await CardsAsync(me, [me, target.Id], ct);
        async Task<CompareSideDto> Side(Guid id)
        {
            var prog = await progression.GetForUserAsync(id, ct);
            var prof = await profiles.GetForUserAsync(id, ct);
            return new CompareSideDto(cards[id], prog.Stats, prog.Derived, prof.Highlights);
        }
        var mine = await progression.GetRecordsForUserAsync(me, ct);
        var theirs = await progression.GetRecordsForUserAsync(target.Id, ct);
        string Key(PersonalRecordDto r) => $"{r.Kind}|{r.SourceId}|{r.Type}";
        var m = mine.ToDictionary(Key);
        var t = theirs.ToDictionary(Key);
        var records = m.Keys.Union(t.Keys).Select(k =>
        {
            var any = m.TryGetValue(k, out var a) ? a : t[k];
            return new CompareRecordDto(any.Kind, any.SourceId, any.Type, a?.Value, t.TryGetValue(k, out var b) ? b.Value : null);
        }).OrderByDescending(r => r.Mine is not null && r.Theirs is not null).ThenBy(r => r.Kind).ToList();
        return new CompareDto(await Side(me), await Side(target.Id), records);
    }

    public async Task<InviteDto> GetInviteAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        await SettleInvitesAsync(me, ct);
        var profile = await EnsureProfileAsync(me, ct);
        await db.SaveChangesAsync(ct);
        var s = await settings.GetSocialAsync(ct);
        var invited = await db.UserProfiles.AsNoTracking().Where(p => p.InvitedById == me)
            .Select(p => new { p.UserId, p.InviteRewardedAt }).ToListAsync(ct);
        var names = await users.GetManyAsync(invited.Select(i => i.UserId), ct);
        var levels = await LevelsAsync(invited.Select(i => i.UserId), ct);
        var list = invited.Where(i => names.ContainsKey(i.UserId))
            .Select(i => new InvitedUserDto(names[i.UserId].UserName, levels.GetValueOrDefault(i.UserId, 1), i.InviteRewardedAt is not null,
                names[i.UserId].CreatedAt))
            .OrderByDescending(i => i.JoinedAt).ToList();
        string? invitedBy = profile.InvitedById is { } by ? (await users.GetAsync(by, ct))?.UserName : null;
        return new InviteDto(profile.InviteCode!, list, s.InviteRewardLevel, s.InviterReward, s.InviteeReward, s.MaxRewardedInvites,
            list.Count(i => i.Rewarded), invitedBy);
    }

    public async Task<InviteLookupDto?> LookupInviteAsync(string code, CancellationToken ct = default)
    {
        var c = InviteCodes.Normalize(code);
        if (c is null) return null;
        var owner = await db.UserProfiles.AsNoTracking().Where(p => p.InviteCode == c).Select(p => (Guid?)p.UserId).FirstOrDefaultAsync(ct);
        if (owner is null) return null;
        var name = (await users.GetAsync(owner.Value, ct))?.UserName;
        return name is null ? null : new InviteLookupDto(c, name);
    }

    public async Task<int> SettleInvitesAsync(Guid? onlyFor = null, CancellationToken ct = default)
    {
        var s = await settings.GetSocialAsync(ct);
        var balance = await settings.GetGameBalanceAsync(ct);
        var minXp = Leveling.TotalXpForLevel(s.InviteRewardLevel, balance.Leveling);
        var pending = await (from p in db.UserProfiles
                             join g in db.UserProgress on p.UserId equals g.UserId
                             where p.InvitedById != null && p.InviteRewardedAt == null && g.TotalXp >= minXp
                                   && (onlyFor == null || p.InvitedById == onlyFor || p.UserId == onlyFor)
                             select p).ToListAsync(ct);
        var settled = 0;
        foreach (var p in pending)
        {
            var inviter = p.InvitedById!.Value;
            var now = clock.UtcNow;
            var day = DateOnly.FromDateTime(now.UtcDateTime);
            var paid = await db.UserProfiles.CountAsync(x => x.InvitedById == inviter && x.InviteRewardedAt != null, ct);
            // Past the cap the invitee is still rewarded; the inviter is not (fake-account farming).
            if (paid < s.MaxRewardedInvites)
                db.RewardGrants.Add(RewardGrant.Create(inviter, GrantKinds.Invite, p.UserId, "inviter", s.InviterReward, day, now));
            db.RewardGrants.Add(RewardGrant.Create(p.UserId, GrantKinds.Invite, inviter, "invitee", s.InviteeReward, day, now));
            p.MarkInviteRewarded(now);
            await db.SaveChangesAsync(ct);
            await progression.RebuildAsync(inviter, now, ct);
            await progression.RebuildAsync(p.UserId, now, ct);
            var name = (await users.GetAsync(p.UserId, ct))?.UserName ?? "?";
            if (paid < s.MaxRewardedInvites)
                await notifier.NotifyAsync(inviter, NotificationTypes.InviteReward, new Dictionary<string, string> { ["user"] = name },
                    "/friends/invite", $"invite:{p.UserId}", ct);
            settled++;
        }
        return settled;
    }

    public async Task<PrivacyDto> GetPrivacyAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var p = await db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == me, ct) ?? UserProfile.Create(me, clock.UtcNow);
        return new PrivacyDto(p.Visibility, p.ShowOnline, p.Sharing);
    }

    public async Task<PrivacyDto> UpdatePrivacyAsync(PrivacyUpdate r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var p = await EnsureProfileAsync(me, ct);
        p.SetPrivacy(r.ShowOnline, r.Sharing ?? new FeedSharing(), clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return new PrivacyDto(p.Visibility, p.ShowOnline, p.Sharing);
    }

    public async Task<IReadOnlyDictionary<Guid, UserCardDto>> CardsAsync(Guid viewer, IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) return new Dictionary<Guid, UserCardDto>();
        var names = await users.GetManyAsync(list, ct);
        var levels = await LevelsAsync(list, ct);
        var combats = await db.UserCombats.AsNoTracking().Where(c => list.Contains(c.UserId))
            .Select(c => new { c.UserId, c.Rank, c.ClassKey, c.Title }).ToDictionaryAsync(c => c.UserId, ct);
        var profileRows = await db.UserProfiles.AsNoTracking().Where(p => list.Contains(p.UserId))
            .Select(p => new { p.UserId, HasAvatar = p.AvatarPath != null, p.ShowOnline, p.LastSeenAt }).ToDictionaryAsync(p => p.UserId, ct);
        var friendships = await db.Friendships.AsNoTracking()
            .Where(f => (f.UserLow == viewer && list.Contains(f.UserHigh)) || (f.UserHigh == viewer && list.Contains(f.UserLow))).ToListAsync(ct);
        var blocked = await db.UserBlocks.AsNoTracking().Where(b => b.BlockerId == viewer && list.Contains(b.BlockedId)).Select(b => b.BlockedId)
            .ToListAsync(ct);
        var catalog = await combat.CatalogAsync(ct);

        var result = new Dictionary<Guid, UserCardDto>();
        foreach (var id in list)
        {
            if (!names.TryGetValue(id, out var n)) continue;
            var c = combats.GetValueOrDefault(id);
            var prof = profileRows.GetValueOrDefault(id);
            var f = friendships.FirstOrDefault(x => x.Involves(id));
            var relation = id == viewer ? Relations.Self
                : blocked.Contains(id) ? Relations.Blocked
                : f is null ? Relations.None
                : f.Status == FriendshipStatus.Accepted ? Relations.Friend
                : f.RequesterId == viewer ? Relations.Outgoing : Relations.Incoming;
            // L8 — presence is shown to friends only, and only when the user allows it.
            PresenceDto? pres = null;
            if ((relation is Relations.Friend or Relations.Self) && (prof?.ShowOnline ?? true))
            {
                var status = presence.StatusOf(id);
                pres = new PresenceDto(status, status == PresenceStatus.Offline ? prof?.LastSeenAt : null);
            }
            var titleKey = c?.Title;
            var title = titleKey is not null && catalog.Titles.TryGetValue(titleKey, out var ts) ? ts.Name : null;
            result[id] = new UserCardDto(id, n.UserName, levels.GetValueOrDefault(id, 1), c?.Rank ?? "E", c?.ClassKey, titleKey, title,
                prof?.HasAvatar ?? false, relation, pres);
        }
        return result;
    }

    // ------------------------------------------------------------------------------------------------ internals

    private async Task<Dictionary<Guid, int>> LevelsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.ToList();
        var balance = await settings.GetGameBalanceAsync(ct);
        var xp = await db.UserProgress.AsNoTracking().Where(p => list.Contains(p.UserId)).Select(p => new { p.UserId, p.TotalXp }).ToListAsync(ct);
        return xp.ToDictionary(x => x.UserId, x => Leveling.FromTotalXp(x.TotalXp, balance.Leveling).Level);
    }

    private Task<int> CountFriendsAsync(Guid me, CancellationToken ct) =>
        db.Friendships.CountAsync(f => f.Status == FriendshipStatus.Accepted && (f.UserLow == me || f.UserHigh == me), ct);

    private async Task<UserProfile> EnsureProfileAsync(Guid uid, CancellationToken ct)
    {
        var p = await db.UserProfiles.FirstOrDefaultAsync(x => x.UserId == uid, ct);
        if (p is null)
        {
            p = UserProfile.Create(uid, clock.UtcNow);
            db.UserProfiles.Add(p);
        }
        if (p.InviteCode is null)
        {
            string code;
            do code = InviteCodes.New();
            while (await db.UserProfiles.AnyAsync(x => x.InviteCode == code, ct));
            p.EnsureInviteCode(() => code);
        }
        return p;
    }

    private async Task<FriendsDto> BuildFriendsAsync(Guid me, CancellationToken ct)
    {
        var rows = await db.Friendships.AsNoTracking().Where(f => f.UserLow == me || f.UserHigh == me).ToListAsync(ct);
        var blocked = await db.UserBlocks.AsNoTracking().Where(b => b.BlockerId == me).OrderByDescending(b => b.CreatedAt).Select(b => b.BlockedId)
            .ToListAsync(ct);
        var cards = await CardsAsync(me, rows.Select(r => r.Other(me)).Concat(blocked), ct);
        var s = await settings.GetSocialAsync(ct);
        UserCardDto? Card(Guid id) => cards.GetValueOrDefault(id);
        var friends = rows.Where(r => r.Status == FriendshipStatus.Accepted && Card(r.Other(me)) is not null)
            .Select(r => new FriendDto(Card(r.Other(me))!, r.AcceptedAt ?? r.CreatedAt))
            // Online and training friends first, then by name.
            .OrderBy(f => f.User.Presence?.Status switch { PresenceStatus.Training => 0, PresenceStatus.Online => 1, _ => 2 })
            .ThenBy(f => f.User.UserName, StringComparer.OrdinalIgnoreCase).ToList();
        var incoming = rows.Where(r => r.Status == FriendshipStatus.Pending && r.AddresseeId == me && Card(r.RequesterId) is not null)
            .OrderByDescending(r => r.CreatedAt).Select(r => new FriendRequestDto(r.Id, Card(r.RequesterId)!, r.CreatedAt)).ToList();
        var outgoing = rows.Where(r => r.Status == FriendshipStatus.Pending && r.RequesterId == me && Card(r.AddresseeId) is not null)
            .OrderByDescending(r => r.CreatedAt).Select(r => new FriendRequestDto(r.Id, Card(r.AddresseeId)!, r.CreatedAt)).ToList();
        return new FriendsDto(friends, incoming, outgoing, blocked.Where(b => Card(b) is not null).Select(b => Card(b)!).ToList(), s.MaxFriends);
    }
}
