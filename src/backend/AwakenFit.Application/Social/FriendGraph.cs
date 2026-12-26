using AwakenFit.Application.Common;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Social;

/// <summary>Friendship and block lookups shared by profiles, chat and the feed.</summary>
public interface IFriendGraph
{
    Task<bool> AreFriendsAsync(Guid a, Guid b, CancellationToken ct = default);
    Task<bool> BlockedEitherWayAsync(Guid a, Guid b, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> FriendIdsAsync(Guid userId, CancellationToken ct = default);
    /// <summary>Spec §9 privacy: public = every signed-in user, friends = friends, private = only the owner. Admins see all.</summary>
    Task<bool> CanViewProfileAsync(Guid? viewer, Guid target, bool viewerIsAdmin, CancellationToken ct = default);
}

public sealed class FriendGraph(IAppDbContext db) : IFriendGraph
{
    public Task<bool> AreFriendsAsync(Guid a, Guid b, CancellationToken ct = default)
    {
        var (low, high) = Friendship.Pair(a, b);
        return db.Friendships.AnyAsync(f => f.UserLow == low && f.UserHigh == high && f.Status == FriendshipStatus.Accepted, ct);
    }

    public Task<bool> BlockedEitherWayAsync(Guid a, Guid b, CancellationToken ct = default) =>
        db.UserBlocks.AnyAsync(x => (x.BlockerId == a && x.BlockedId == b) || (x.BlockerId == b && x.BlockedId == a), ct);

    public async Task<IReadOnlyList<Guid>> FriendIdsAsync(Guid userId, CancellationToken ct = default) =>
        await db.Friendships.AsNoTracking().Where(f => f.Status == FriendshipStatus.Accepted && (f.UserLow == userId || f.UserHigh == userId))
            .Select(f => f.UserLow == userId ? f.UserHigh : f.UserLow).ToListAsync(ct);

    public async Task<bool> CanViewProfileAsync(Guid? viewer, Guid target, bool viewerIsAdmin, CancellationToken ct = default)
    {
        if (viewer == target || viewerIsAdmin) return true;
        if (viewer is not { } v) return false;
        if (await BlockedEitherWayAsync(v, target, ct)) return false;
        var visibility = await db.UserProfiles.AsNoTracking().Where(p => p.UserId == target).Select(p => (ProfileVisibility?)p.Visibility)
            .FirstOrDefaultAsync(ct) ?? ProfileVisibility.Friends;
        return visibility switch
        {
            ProfileVisibility.Public => true,
            ProfileVisibility.Friends => await AreFriendsAsync(v, target, ct),
            _ => false,
        };
    }
}
