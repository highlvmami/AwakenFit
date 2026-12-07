namespace AwakenFit.Domain.Combat;

/// <summary>A hunter's combat state: rank (A5), class (A6), skills (A7) and active title (A9).</summary>
public class UserCombat
{
    public Guid UserId { get; private set; }
    public string Rank { get; private set; } = "E";
    public string? ClassKey { get; private set; }
    public DateTimeOffset? AwakenedAt { get; private set; }
    public string? Title { get; private set; }
    /// <summary>Skill key → learned level.</summary>
    public Dictionary<string, int> Skills { get; private set; } = new();
    /// <summary>Active skills taken into battle, in priority order.</summary>
    public List<string> Equipped { get; private set; } = [];
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserCombat() { }

    public static UserCombat Create(Guid userId, DateTimeOffset now) => new() { UserId = userId, UpdatedAt = now };

    public void SetRank(string rank, DateTimeOffset now)
    {
        HunterRanks.Require(rank, "rank");
        Rank = rank;
        UpdatedAt = now;
    }

    public void Awaken(string classKey, DateTimeOffset now)
    {
        ClassKey = classKey;
        AwakenedAt ??= now;
        // A new class means a new tree: class skills of the old one are refunded.
        UpdatedAt = now;
    }

    public void ClearClass(DateTimeOffset now)
    {
        ClassKey = null;
        AwakenedAt = null;
        UpdatedAt = now;
    }

    public void SetTitle(string? key, DateTimeOffset now)
    {
        Title = key;
        UpdatedAt = now;
    }

    public void Learn(string skill, DateTimeOffset now)
    {
        Skills = new Dictionary<string, int>(Skills) { [skill] = (Skills.TryGetValue(skill, out var l) ? l : 0) + 1 };
        UpdatedAt = now;
    }

    public void Forget(IEnumerable<string> skills, DateTimeOffset now)
    {
        var drop = skills.ToHashSet();
        Skills = Skills.Where(kv => !drop.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
        Equipped = Equipped.Where(k => !drop.Contains(k)).ToList();
        UpdatedAt = now;
    }

    public void SetEquipped(IReadOnlyList<string> keys, DateTimeOffset now)
    {
        Equipped = keys.Distinct().ToList();
        UpdatedAt = now;
    }

    public void ResetSkills(DateTimeOffset now)
    {
        Skills = new();
        Equipped = [];
        UpdatedAt = now;
    }
}

public static class BattleKinds
{
    public const string Gate = "gate";
    public const string Boss = "boss";
    public const string Exam = "exam";
    /// <summary>D4 — a duel; the source key is the defender's id.</summary>
    public const string Pvp = "pvp";
}

/// <summary>A fought battle with its seed and log, so it can be replayed.</summary>
public class Battle
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public string SourceKey { get; private set; } = string.Empty;
    public int Seed { get; private set; }
    public bool Won { get; private set; }
    public int Turns { get; private set; }
    public DateOnly Day { get; private set; }
    /// <summary>ISO week (yyyy-Www) for weekly bosses.</summary>
    public string Week { get; private set; } = string.Empty;
    /// <summary>Hero and enemy snapshots plus the event log, as JSON.</summary>
    public string Data { get; private set; } = "{}";
    public bool Rewarded { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Battle() { }

    public static Battle Create(Guid userId, string kind, string sourceKey, int seed, bool won, int turns, DateOnly day, string week, string data,
        bool rewarded, DateTimeOffset now) => new()
    {
        UserId = userId, Kind = kind, SourceKey = sourceKey, Seed = seed, Won = won, Turns = turns, Day = day, Week = week, Data = data,
        Rewarded = rewarded, CreatedAt = now,
    };
}

public static class CodexKinds
{
    public const string Monster = "monster";
    public const string Item = "item";
    public const string Gate = "gate";
    public const string Boss = "boss";
    public static readonly IReadOnlyList<string> All = [Monster, Item, Gate, Boss];
}

/// <summary>J6 — something the hunter has met or found.</summary>
public class CodexEntry
{
    public Guid UserId { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public string Key { get; private set; } = string.Empty;
    public DateTimeOffset FoundAt { get; private set; }

    private CodexEntry() { }

    public static CodexEntry Create(Guid userId, string kind, string key, DateTimeOffset now) => new() { UserId = userId, Kind = kind, Key = key, FoundAt = now };
}

/// <summary>J2 — a random event that opened for one hunter.</summary>
public class UserEvent
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string EventKey { get; private set; } = string.Empty;
    public DateOnly Day { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public double XpMultiplier { get; private set; } = 1;
    public DateTimeOffset? CompletedAt { get; private set; }
    public bool Seen { get; private set; }

    private UserEvent() { }

    public static UserEvent Create(Guid userId, string key, DateOnly day, DateTimeOffset starts, DateTimeOffset ends, double multiplier) => new()
    {
        UserId = userId, EventKey = key, Day = day, StartsAt = starts, EndsAt = ends, XpMultiplier = multiplier,
    };

    public void Complete(DateTimeOffset at) => CompletedAt ??= at;
    public void MarkSeen() => Seen = true;
}
