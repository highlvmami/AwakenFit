namespace AwakenFit.Domain.Social;

/// <summary>D6 — what can show up in the activity feed. Users choose which kinds their friends see.</summary>
public static class FeedKinds
{
    public const string Workout = "workout";
    public const string LevelUp = "level";
    public const string Record = "record";
    public const string Achievement = "achievement";
    public const string RankUp = "rank";
    public const string Boss = "boss";

    public static readonly IReadOnlyList<string> All = [Workout, LevelUp, Record, Achievement, RankUp, Boss];
}

/// <summary>D6 — what a user shares with friends. Applied when the feed is read, so turning a kind off also hides old items.</summary>
public sealed record FeedSharing
{
    public bool Workouts { get; init; } = true;
    public bool LevelUps { get; init; } = true;
    public bool Records { get; init; } = true;
    public bool Achievements { get; init; } = true;
    public bool Combat { get; init; } = true;
    /// <summary>Workout photos (halı saha) only appear when this is on and the single item was marked as shared.</summary>
    public bool Photos { get; init; }

    public bool Shares(string kind) => kind switch
    {
        FeedKinds.Workout => Workouts,
        FeedKinds.LevelUp => LevelUps,
        FeedKinds.Record => Records,
        FeedKinds.Achievement => Achievements,
        FeedKinds.RankUp or FeedKinds.Boss => Combat,
        _ => false,
    };
}

/// <summary>One item of the activity feed.</summary>
public class FeedEvent
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    /// <summary>Makes publishing idempotent: one item per (user, ref key), e.g. "workout:{id}" or "level:12".</summary>
    public string RefKey { get; private set; } = string.Empty;
    public Guid? WorkoutId { get; private set; }
    /// <summary>Small display payload (sport, minutes, level, achievement key...).</summary>
    public Dictionary<string, string> Data { get; private set; } = new();
    public bool PhotoShared { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private FeedEvent() { }

    public static FeedEvent Create(Guid userId, string kind, string refKey, Dictionary<string, string> data, DateTimeOffset at, Guid? workoutId = null) =>
        new() { UserId = userId, Kind = kind, RefKey = refKey, Data = data, CreatedAt = at, WorkoutId = workoutId };

    public void SharePhoto(bool share) => PhotoShared = share;
}

public class FeedReaction
{
    public Guid EventId { get; private set; }
    public Guid UserId { get; private set; }
    public string Reaction { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private FeedReaction() { }

    public static FeedReaction Create(Guid eventId, Guid userId, string reaction, DateTimeOffset now) =>
        new() { EventId = eventId, UserId = userId, Reaction = reaction, CreatedAt = now };

    public void Change(string reaction, DateTimeOffset now)
    {
        Reaction = reaction;
        CreatedAt = now;
    }
}
