using AwakenFit.Domain.Catalog;

namespace AwakenFit.Domain.Motivation;

/// <summary>One admin-managed content row (quest / achievement / chain / combo / message / lock) with its spec as JSON.</summary>
public class ContentDefinition
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Type { get; private set; } = string.Empty;
    public string Key { get; private set; } = string.Empty;
    public string Json { get; private set; } = "{}";
    public bool IsActive { get; private set; } = true;
    public int SortOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private ContentDefinition() { }

    public static ContentDefinition Create(string type, string key, string json, bool isActive, int sortOrder, DateTimeOffset now) => new()
    {
        Type = ContentTypes.Normalize(type), Key = Slug.Normalize(key), Json = json, IsActive = isActive, SortOrder = sortOrder,
        CreatedAt = now, UpdatedAt = now,
    };

    public void Update(string json, bool isActive, int sortOrder, DateTimeOffset now)
    {
        Json = json;
        IsActive = isActive;
        SortOrder = sortOrder;
        UpdatedAt = now;
    }
}

/// <summary>Per-user motivation state that is not derived from history.</summary>
public class UserMotivation
{
    public Guid UserId { get; private set; }
    /// <summary>H10 — the user's quest difficulty factor.</summary>
    public double Difficulty { get; private set; } = 1;
    /// <summary>Last local day whose quests were generated (rollover runs from here).</summary>
    public DateOnly? LastRolloverDay { get; private set; }
    public DateOnly? LastBonusDay { get; private set; }
    public int BonusCalendarDay { get; private set; }
    /// <summary>Admin rerolls of the daily set (changes the seed of the pick).</summary>
    public int Rerolls { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserMotivation() { }

    public static UserMotivation Create(Guid userId, DateTimeOffset now) => new() { UserId = userId, UpdatedAt = now };

    public void SetDifficulty(double value, DateTimeOffset now) { Difficulty = value; UpdatedAt = now; }
    public void RolledOver(DateOnly day, DateTimeOffset now) { LastRolloverDay = day; UpdatedAt = now; }
    public void Reroll(DateTimeOffset now) { Rerolls++; UpdatedAt = now; }

    public void ClaimBonus(DateOnly day, int calendarDay, DateTimeOffset now)
    {
        if (LastBonusDay == day) throw new DomainException("Daily bonus already claimed", "BONUS_ALREADY_CLAIMED");
        LastBonusDay = day;
        BonusCalendarDay = calendarDay;
        UpdatedAt = now;
    }

    public void Reset(DateTimeOffset now)
    {
        Difficulty = 1;
        LastRolloverDay = null;
        LastBonusDay = null;
        BonusCalendarDay = 0;
        UpdatedAt = now;
    }
}

public enum UserQuestKind { Daily, Weekly, Penalty, Goal }

public enum QuestStatus { Active, Completed, Failed }

/// <summary>A quest handed to a user for a period, with its target frozen at creation (H10).</summary>
public class UserQuest
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public UserQuestKind Kind { get; private set; }
    public Guid? DefinitionId { get; private set; }
    public Guid? GoalId { get; private set; }
    public LocalizedText Name { get; private set; } = new("");
    public LocalizedText Description { get; private set; } = new("");
    public string Icon { get; private set; } = "📜";
    public QuestMetric Metric { get; private set; }
    public MetricFilter Filter { get; private set; } = new();
    public double Target { get; private set; }
    public double Progress { get; private set; }
    public Reward Reward { get; private set; } = new();
    /// <summary>Local days, inclusive.</summary>
    public DateOnly PeriodStart { get; private set; }
    public DateOnly PeriodEnd { get; private set; }
    public QuestStatus Status { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    /// <summary>Once the period is over the result is frozen.</summary>
    public bool Closed { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private UserQuest() { }

    public static UserQuest Create(Guid userId, UserQuestKind kind, Guid? definitionId, Guid? goalId, LocalizedText name, LocalizedText description,
        string icon, QuestMetric metric, MetricFilter filter, double target, Reward reward, DateOnly start, DateOnly end, DateTimeOffset now) => new()
    {
        UserId = userId, Kind = kind, DefinitionId = definitionId, GoalId = goalId, Name = name, Description = description, Icon = icon,
        Metric = metric, Filter = filter, Target = Math.Max(0.01, target), Reward = reward, PeriodStart = start, PeriodEnd = end,
        Status = QuestStatus.Active, CreatedAt = now,
    };

    /// <summary>Updates progress while the period is open; completion can be lost again if the workouts behind it are removed.</summary>
    public bool Track(double progress, DateTimeOffset now)
    {
        if (Closed) return false;
        var before = Status;
        Progress = Math.Round(progress, 2);
        if (Progress >= Target)
        {
            if (Status != QuestStatus.Completed) CompletedAt = now;
            Status = QuestStatus.Completed;
        }
        else
        {
            Status = QuestStatus.Active;
            CompletedAt = null;
        }
        return before != Status;
    }

    public void Close()
    {
        if (Closed) return;
        Closed = true;
        if (Status != QuestStatus.Completed) Status = QuestStatus.Failed;
    }
}

public static class GrantKinds
{
    public const string Quest = "quest";
    public const string Hidden = "hidden";
    public const string Achievement = "achievement";
    public const string Chain = "chain";
    public const string Combo = "combo";
    public const string StreakMilestone = "streak";
    public const string StreakDay = "streak-day";
    public const string DailyBonus = "daily-bonus";
    public const string Goal = "goal";
    public const string Admin = "admin";
    public const string Gate = "gate";
    public const string Boss = "boss";
    public const string Exam = "exam";
    /// <summary>One-time chest and bonus when a rank exam is passed.</summary>
    public const string RankChest = "rank-chest";
    public const string Codex = "codex";
    public const string Event = "event";
    /// <summary>L7 — invite rewards (both sides).</summary>
    public const string Invite = "invite";
    /// <summary>Stage 10 — guild weekly quests (D2), raids (D5), world boss (J7), PvP wins (D4), challenges (D7),
    /// training partners (H5) and the halı saha team bonus.</summary>
    public const string GuildQuest = "guild-quest";
    public const string Raid = "raid";
    public const string WorldBoss = "world-boss";
    public const string Pvp = "pvp";
    public const string Challenge = "challenge";
    public const string Partner = "partner";
    public const string Team = "team";
    /// <summary>Stage 12 — season pass claims (E4), event quests (F1) and prestige rewards (J5).</summary>
    public const string SeasonPass = "season-pass";
    public const string EventQuest = "event-quest";
    public const string Prestige = "prestige";

    /// <summary>Once earned these are never taken back (badges, milestones, claimed bonuses).</summary>
    public static bool IsSticky(string kind) => kind is Achievement or Chain or StreakMilestone or DailyBonus or Goal or Admin or Hidden
        or Gate or Boss or Exam or Codex or Event or Invite or GuildQuest or Raid or WorldBoss or Pvp or Challenge or Partner or Team or SeasonPass or EventQuest or Prestige;
}

/// <summary>A reward that entered the progression ledger from a motivation source.</summary>
public class RewardGrant
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public Guid? SourceId { get; private set; }
    /// <summary>Distinguishes several grants of one source (tier, step, day...).</summary>
    public string Key { get; private set; } = string.Empty;
    public long Xp { get; private set; }
    public long Gold { get; private set; }
    public long Diamonds { get; private set; }
    public Dictionary<string, double> StatProgress { get; private set; } = new();
    public int BonusPoints { get; private set; }
    /// <summary>Stage 7 — items of the reward (delivered once, see ItemDelivery).</summary>
    public Dictionary<string, int> Items { get; private set; } = new();
    public DateOnly Day { get; private set; }
    public DateTimeOffset GrantedAt { get; private set; }

    private RewardGrant() { }

    public static RewardGrant Create(Guid userId, string kind, Guid? sourceId, string key, Reward reward, DateOnly day, DateTimeOffset now) => new()
    {
        UserId = userId, Kind = kind, SourceId = sourceId, Key = key, Xp = reward.Xp, Gold = reward.Gold, Diamonds = reward.Diamonds,
        StatProgress = reward.Stats.Where(kv => kv.Value != 0).ToDictionary(kv => Progression.StatMap.Code(kv.Key), kv => kv.Value),
        BonusPoints = reward.BonusPoints, Items = reward.Items.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value),
        Day = day, GrantedAt = now,
    };

    public string Identity => $"{Kind}|{SourceId}|{Key}";
}

public enum GoalStatus { Active, Completed, Expired, Cancelled }

/// <summary>F5 — "20 pull-ups by the end of the month".</summary>
public class UserGoal
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public QuestMetric Metric { get; private set; }
    public MetricFilter Filter { get; private set; } = new();
    public double Target { get; private set; }
    public double Progress { get; private set; }
    public DateOnly StartDay { get; private set; }
    public DateOnly Deadline { get; private set; }
    public GoalStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    private UserGoal() { }

    public static UserGoal Create(Guid userId, string title, QuestMetric metric, MetricFilter filter, double target, DateOnly today,
        DateOnly deadline, GoalBalance b, DateTimeOffset now)
    {
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 80) throw new DomainException("Goal title must be 2-80 characters", "GOAL_INVALID");
        if (QuestMetrics.IsStateMetric(metric) && metric is not (QuestMetric.LongestStreak or QuestMetric.CurrentStreak))
            throw new DomainException("Unsupported goal metric", "GOAL_INVALID");
        if (target is <= 0 or > 1_000_000) throw new DomainException("Goal target out of range", "GOAL_INVALID");
        if (deadline <= today || deadline.DayNumber - today.DayNumber > b.MaxDays)
            throw new DomainException("Deadline must be in the future and within the allowed range", "GOAL_DEADLINE");
        return new UserGoal
        {
            UserId = userId, Title = title, Metric = metric, Filter = filter, Target = target, StartDay = today, Deadline = deadline,
            Status = GoalStatus.Active, CreatedAt = now,
        };
    }

    public bool Track(double progress, DateOnly today, DateTimeOffset now)
    {
        if (Status is GoalStatus.Cancelled or GoalStatus.Completed) return false;
        Progress = Math.Round(progress, 2);
        if (Progress >= Target)
        {
            Status = GoalStatus.Completed;
            CompletedAt = now;
            return true;
        }
        if (today > Deadline) Status = GoalStatus.Expired;
        return false;
    }

    public void Cancel()
    {
        if (Status != GoalStatus.Active) throw new DomainException("Only active goals can be cancelled", "GOAL_INVALID");
        Status = GoalStatus.Cancelled;
    }
}

/// <summary>A declared rest day: no penalty, streak kept (spec §6 + B6).</summary>
public class RestDay
{
    public Guid UserId { get; private set; }
    public DateOnly Day { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private RestDay() { }

    public static RestDay Create(Guid userId, DateOnly day, DateTimeOffset now) => new() { UserId = userId, Day = day, CreatedAt = now };
}

/// <summary>J3 — the user's own sleep entry for a night, ending on <see cref="Day"/>.</summary>
public class SleepLog
{
    public Guid UserId { get; private set; }
    public DateOnly Day { get; private set; }
    public double Hours { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private SleepLog() { }

    public static SleepLog Create(Guid userId, DateOnly day, double hours, DateTimeOffset now)
    {
        if (hours is < 0 or > 16) throw new DomainException("Sleep must be 0-16 hours", "SLEEP_INVALID");
        return new SleepLog { UserId = userId, Day = day, Hours = Math.Round(hours, 1), CreatedAt = now };
    }

    public void Update(double hours)
    {
        if (hours is < 0 or > 16) throw new DomainException("Sleep must be 0-16 hours", "SLEEP_INVALID");
        Hours = Math.Round(hours, 1);
    }
}
