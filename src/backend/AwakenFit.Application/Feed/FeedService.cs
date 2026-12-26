using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Feed;

public sealed record FeedItemDto(Guid Id, UserCardDto User, string Kind, IReadOnlyDictionary<string, string> Data, DateTimeOffset CreatedAt,
    IReadOnlyDictionary<string, int> Reactions, string? MyReaction, Guid? PhotoId, bool PhotoShared, bool CanSharePhoto);

public sealed record FeedPageDto(IReadOnlyList<FeedItemDto> Items, bool HasMore, IReadOnlyList<string> Reactions);

public sealed record ReactRequest(string? Reaction);

public sealed record SharePhotoRequest(bool Share);

/// <summary>Adds feed items. Idempotent per (user, ref key), so a progression rebuild never posts twice.</summary>
public interface IFeedPublisher
{
    Task PublishAsync(Guid userId, string kind, string refKey, Dictionary<string, string> data, DateTimeOffset at, Guid? workoutId = null,
        CancellationToken ct = default);
    /// <summary>Removes the items of deleted workouts.</summary>
    Task RetractAsync(Guid userId, IEnumerable<string> refKeys, CancellationToken ct = default);
}

public interface IFeedService
{
    Task<FeedPageDto> GetAsync(DateTimeOffset? before, string? userName, CancellationToken ct = default);
    Task<FeedItemDto> ReactAsync(Guid eventId, ReactRequest request, CancellationToken ct = default);
    Task<FeedItemDto> SharePhotoAsync(Guid eventId, SharePhotoRequest request, CancellationToken ct = default);
}

/// <summary>Writes feed items into the caller's unit of work; the caller saves.</summary>
public sealed class FeedPublisher(IAppDbContext db) : IFeedPublisher
{
    public async Task PublishAsync(Guid userId, string kind, string refKey, Dictionary<string, string> data, DateTimeOffset at, Guid? workoutId = null,
        CancellationToken ct = default)
    {
        if (db.FeedEvents.Local.Any(e => e.UserId == userId && e.RefKey == refKey)) return;
        if (await db.FeedEvents.AnyAsync(e => e.UserId == userId && e.RefKey == refKey, ct)) return;
        db.FeedEvents.Add(FeedEvent.Create(userId, kind, refKey, data, at, workoutId));
    }

    public async Task RetractAsync(Guid userId, IEnumerable<string> refKeys, CancellationToken ct = default)
    {
        var keys = refKeys.ToList();
        if (keys.Count == 0) return;
        var rows = await db.FeedEvents.Where(e => e.UserId == userId && keys.Contains(e.RefKey)).ToListAsync(ct);
        if (rows.Count == 0) return;
        var ids = rows.Select(r => r.Id).ToList();
        db.FeedReactions.RemoveRange(await db.FeedReactions.Where(r => ids.Contains(r.EventId)).ToListAsync(ct));
        db.FeedEvents.RemoveRange(rows);
    }
}

/// <summary>D6 — the activity feed: your own items and your friends' (what they chose to share), with reactions.</summary>
public sealed class FeedService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    IUserDirectory users,
    ISystemSettingsService settings,
    IFriendGraph graph,
    ISocialService social,
    INotifier notifier) : IFeedService
{
    public async Task<FeedPageDto> GetAsync(DateTimeOffset? before, string? userName, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetSocialAsync(ct);
        List<Guid> authors;
        if (!string.IsNullOrWhiteSpace(userName))
        {
            // One person's items (their profile page): only when the viewer may see that profile.
            var target = await users.FindByUserNameAsync(userName, ct) ?? throw new NotFoundException("User not found");
            if (target.Id != me && !await graph.AreFriendsAsync(me, target.Id, ct)) return new FeedPageDto([], false, s.Reactions);
            authors = [target.Id];
        }
        else authors = [me, .. await graph.FriendIdsAsync(me, ct)];

        var sharing = await db.UserProfiles.AsNoTracking().Where(p => authors.Contains(p.UserId)).Select(p => new { p.UserId, p.Sharing })
            .ToDictionaryAsync(p => p.UserId, p => p.Sharing, ct);
        // Kinds each author shares; turning a kind off hides old items too.
        var q = db.FeedEvents.AsNoTracking().Where(e => authors.Contains(e.UserId));
        if (before is { } b) q = q.Where(e => e.CreatedAt < b);
        var candidates = await q.OrderByDescending(e => e.CreatedAt).Take(s.FeedPageSize * 4 + 1).ToListAsync(ct);
        var visible = candidates.Where(e => e.UserId == me || (sharing.GetValueOrDefault(e.UserId) ?? new FeedSharing()).Shares(e.Kind)).ToList();
        var page = visible.Take(s.FeedPageSize).ToList();
        var hasMore = visible.Count > s.FeedPageSize || candidates.Count > s.FeedPageSize * 4;
        return new FeedPageDto(await ToDtosAsync(me, page, sharing, ct), hasMore, s.Reactions);
    }

    public async Task<FeedItemDto> ReactAsync(Guid eventId, ReactRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var ev = await VisibleEventAsync(me, eventId, ct);
        var s = await settings.GetSocialAsync(ct);
        var existing = await db.FeedReactions.FirstOrDefaultAsync(x => x.EventId == eventId && x.UserId == me, ct);
        var now = clock.UtcNow;
        if (string.IsNullOrEmpty(r.Reaction))
        {
            if (existing is not null) db.FeedReactions.Remove(existing);
        }
        else
        {
            if (!s.Reactions.Contains(r.Reaction)) throw new DomainException("Unknown reaction", "FEED_REACTION");
            if (existing is null) db.FeedReactions.Add(FeedReaction.Create(eventId, me, r.Reaction, now));
            else existing.Change(r.Reaction, now);
        }
        await db.SaveChangesAsync(ct);
        if (!string.IsNullOrEmpty(r.Reaction) && ev.UserId != me)
        {
            var lang = (await users.GetAsync(ev.UserId, ct))?.Language ?? "tr";
            await notifier.NotifyAsync(ev.UserId, NotificationTypes.Reaction,
                new Dictionary<string, string> { ["user"] = user.UserName ?? "?", ["reaction"] = NotificationTexts.Reaction(lang, r.Reaction) },
                "/feed", $"reaction:{eventId}:{me}", ct);
        }
        return (await ToDtosAsync(me, [ev], null, ct))[0];
    }

    public async Task<FeedItemDto> SharePhotoAsync(Guid eventId, SharePhotoRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var ev = await db.FeedEvents.FirstOrDefaultAsync(e => e.Id == eventId && e.UserId == me, ct) ?? throw new NotFoundException("Item not found");
        if (ev.WorkoutId is null) throw new DomainException("This item has no photo", "FEED_NO_PHOTO");
        ev.SharePhoto(r.Share);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync(me, [ev], null, ct))[0];
    }

    private async Task<FeedEvent> VisibleEventAsync(Guid me, Guid id, CancellationToken ct)
    {
        var ev = await db.FeedEvents.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw new NotFoundException("Item not found");
        if (ev.UserId == me) return ev;
        if (!await graph.AreFriendsAsync(me, ev.UserId, ct)) throw new NotFoundException("Item not found");
        var sharing = await db.UserProfiles.AsNoTracking().Where(p => p.UserId == ev.UserId).Select(p => p.Sharing).FirstOrDefaultAsync(ct) ?? new FeedSharing();
        if (!sharing.Shares(ev.Kind)) throw new NotFoundException("Item not found");
        return ev;
    }

    private async Task<List<FeedItemDto>> ToDtosAsync(Guid me, IReadOnlyList<FeedEvent> events, IReadOnlyDictionary<Guid, FeedSharing>? sharing,
        CancellationToken ct)
    {
        if (events.Count == 0) return [];
        var ids = events.Select(e => e.Id).ToList();
        var reactions = await db.FeedReactions.AsNoTracking().Where(r => ids.Contains(r.EventId)).ToListAsync(ct);
        var cards = await social.CardsAsync(me, events.Select(e => e.UserId), ct);
        var authorIds = events.Select(e => e.UserId).Distinct().ToList();
        sharing ??= await db.UserProfiles.AsNoTracking().Where(p => authorIds.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, p => p.Sharing, ct);
        var workoutIds = events.Where(e => e.WorkoutId != null).Select(e => e.WorkoutId!.Value).ToList();
        var photos = await db.WorkoutPhotos.AsNoTracking().Where(p => p.WorkoutId != null && workoutIds.Contains(p.WorkoutId.Value))
            .Select(p => new { p.WorkoutId, p.Id }).ToListAsync(ct);
        var list = new List<FeedItemDto>();
        foreach (var e in events)
        {
            if (!cards.TryGetValue(e.UserId, out var card)) continue;
            var mine = reactions.Where(r => r.EventId == e.Id).ToList();
            var photo = e.WorkoutId is { } w ? photos.FirstOrDefault(p => p.WorkoutId == w)?.Id : null;
            var photosOn = (sharing.GetValueOrDefault(e.UserId) ?? new FeedSharing()).Photos;
            // Friends see the photo only when both the item and the owner's setting allow it; the owner always sees their own.
            var showPhoto = photo is not null && (e.UserId == me || (e.PhotoShared && photosOn));
            list.Add(new FeedItemDto(e.Id, card, e.Kind, e.Data, e.CreatedAt,
                mine.GroupBy(r => r.Reaction).ToDictionary(g => g.Key, g => g.Count()),
                mine.FirstOrDefault(r => r.UserId == me)?.Reaction, showPhoto ? photo : null, e.PhotoShared,
                e.UserId == me && photo is not null));
        }
        return list;
    }
}
