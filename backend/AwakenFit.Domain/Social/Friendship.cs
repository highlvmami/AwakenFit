namespace AwakenFit.Domain.Social;

public enum FriendshipStatus { Pending, Accepted }

/// <summary>D1 — a friend request that becomes a friendship once the other side accepts it.</summary>
public class Friendship
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid RequesterId { get; private set; }
    public Guid AddresseeId { get; private set; }
    /// <summary>The smaller id of the pair, so one pair can only have one row (unique index with <see cref="UserHigh"/>).</summary>
    public Guid UserLow { get; private set; }
    public Guid UserHigh { get; private set; }
    public FriendshipStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }

    private Friendship() { }

    public static Friendship Request(Guid from, Guid to, DateTimeOffset now)
    {
        if (from == to) throw new DomainException("You cannot add yourself", "FRIEND_SELF");
        var (low, high) = Pair(from, to);
        return new Friendship { RequesterId = from, AddresseeId = to, UserLow = low, UserHigh = high, Status = FriendshipStatus.Pending, CreatedAt = now };
    }

    public void Accept(Guid by, DateTimeOffset now)
    {
        if (Status != FriendshipStatus.Pending) throw new DomainException("Already friends", "FRIEND_EXISTS");
        if (by != AddresseeId) throw new DomainException("Only the receiver can accept", "FRIEND_NOT_RECEIVER");
        Status = FriendshipStatus.Accepted;
        AcceptedAt = now;
    }

    public Guid Other(Guid me) => me == RequesterId ? AddresseeId : RequesterId;

    public bool Involves(Guid user) => RequesterId == user || AddresseeId == user;

    public static (Guid Low, Guid High) Pair(Guid a, Guid b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);
}

/// <summary>D1 — a blocked user cannot send requests or messages and does not see the blocker in search or the feed.</summary>
public class UserBlock
{
    public Guid BlockerId { get; private set; }
    public Guid BlockedId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private UserBlock() { }

    public static UserBlock Create(Guid blocker, Guid blocked, DateTimeOffset now)
    {
        if (blocker == blocked) throw new DomainException("You cannot block yourself", "BLOCK_SELF");
        return new UserBlock { BlockerId = blocker, BlockedId = blocked, CreatedAt = now };
    }
}
