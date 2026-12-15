using AwakenFit.Domain.Motivation;

namespace AwakenFit.Domain.Combat;

/// <summary>A5 — what promotion to a rank needs: level, a real training task and the exam boss.</summary>
public sealed record RankExam
{
    public string Rank { get; init; } = "D";
    public int MinLevel { get; init; } = 10;
    public TrainingRequirement Requirement { get; init; } = new();
    /// <summary>Monster key of the exam boss.</summary>
    public string Boss { get; init; } = "";
    public Reward Reward { get; init; } = new();
}

/// <summary>Stage 8 numbers (setting "combat", Admin → Savaş).</summary>
public sealed record CombatBalance
{
    public const string SettingKey = "combat";

    public CombatRules Rules { get; init; } = new();
    /// <summary>HP and MP potions taken into one battle at most.</summary>
    public int MaxPotionsPerBattle { get; init; } = 3;
    /// <summary>Weekly boss: attempts per day; one skill point for the first win of the week.</summary>
    public int BossAttemptsPerDay { get; init; } = 3;
    public bool BossNeedsWorkoutThisWeek { get; init; } = true;
    /// <summary>A5 — rank exam tries per day (a lost exam can be retried tomorrow).</summary>
    public int ExamAttemptsPerDay { get; init; } = 1;
    /// <summary>A3 — gate entries per day on top of its clears (losses still cost an entry).</summary>
    public int GateExtraAttempts { get; init; } = 2;
    /// <summary>Dungeon entries per day for each dungeon class, wins and losses together.</summary>
    public Dictionary<string, int> DungeonEntriesPerDay { get; init; } = new() { ["F"] = 6, ["E"] = 5, ["D"] = 4, ["C"] = 4, ["B"] = 3, ["A"] = 3, ["S"] = 2 };
    /// <summary>A6 — awakening level and the diamond price of changing class later.</summary>
    public int AwakeningLevel { get; init; } = 20;
    public int ClassChangeDiamonds { get; init; } = 50;
    /// <summary>A7 — skill points: one per this many levels, plus per rank promotion and per weekly boss win.</summary>
    public int LevelsPerSkillPoint { get; init; } = 2;
    public int SkillPointsPerRank { get; init; } = 2;
    public int SkillPointsPerBossWin { get; init; } = 1;
    public int MaxEquippedSkills { get; init; } = 4;
    /// <summary>J2 — chance that a random event opens on a day, and the earliest/latest local hour.</summary>
    public double EventChancePerDay { get; init; } = 0.4;
    public int EventFromHour { get; init; } = 8;
    public int EventUntilHour { get; init; } = 21;
    /// <summary>J6 — codex completion rewards per category at these percentages.</summary>
    public List<int> CodexMilestones { get; init; } = [25, 50, 75, 100];
    public Reward CodexReward { get; init; } = new() { Gold = 200, Diamonds = 5 };
    public List<RankExam> Exams { get; init; } = DefaultExams();
    /// <summary>Permanent perks of each hunter rank (D-S), the one-time rank chest and the boost after the exam.</summary>
    public List<RankPerk> RankPerks { get; init; } = RankPerkRules.Defaults();
    public int RankBoostHours { get; init; } = 24;
    public double RankBoostFactor { get; init; } = 2;

    public static List<RankExam> DefaultExams()
    {
        RankExam E(string rank, int level, QuestMetric metric, double target, int days, string boss, long gold, long diamonds) => new()
        {
            Rank = rank, MinLevel = level, Requirement = new TrainingRequirement { Metric = metric, Target = target, Days = days }, Boss = boss,
            Reward = new Reward { Xp = 200 * (HunterRanks.Index(rank)), Gold = gold, Diamonds = diamonds },
        };
        return
        [
            E("D", 10, QuestMetric.Workouts, 3, 7, "exam-d", 300, 5),
            E("C", 20, QuestMetric.Workouts, 4, 7, "exam-c", 600, 10),
            E("B", 35, QuestMetric.Minutes, 240, 7, "exam-b", 1200, 20),
            E("A", 50, QuestMetric.Workouts, 5, 7, "exam-a", 2500, 40),
            E("S", 70, QuestMetric.Minutes, 420, 7, "exam-s", 5000, 80),
        ];
    }

    public void Validate()
    {
        void Range(string name, double v, double min, double max)
        {
            if (double.IsNaN(v) || v < min || v > max) throw new DomainException($"{name} must be between {min} and {max}", "COMBAT_INVALID");
        }
        Range(nameof(Rules.MaxTurns), Rules.MaxTurns, 10, 2000);
        Range(nameof(Rules.MinHit), Rules.MinHit, 0, 50);
        Range(nameof(Rules.MaxHit), Rules.MaxHit, 50, 100);
        Range(nameof(Rules.DefenseFactor), Rules.DefenseFactor, 0, 5);
        Range(nameof(Rules.RollMin), Rules.RollMin, 0.1, 1);
        Range(nameof(Rules.RollMax), Rules.RollMax, 1, 3);
        Range(nameof(Rules.PotionBelow), Rules.PotionBelow, 0, 0.9);
        Range(nameof(MaxPotionsPerBattle), MaxPotionsPerBattle, 0, 20);
        Range(nameof(BossAttemptsPerDay), BossAttemptsPerDay, 1, 20);
        Range(nameof(ExamAttemptsPerDay), ExamAttemptsPerDay, 1, 20);
        Range(nameof(GateExtraAttempts), GateExtraAttempts, 0, 20);
        Range(nameof(AwakeningLevel), AwakeningLevel, 1, 1000);
        Range(nameof(ClassChangeDiamonds), ClassChangeDiamonds, 0, 100_000);
        Range(nameof(LevelsPerSkillPoint), LevelsPerSkillPoint, 1, 100);
        Range(nameof(SkillPointsPerRank), SkillPointsPerRank, 0, 50);
        Range(nameof(SkillPointsPerBossWin), SkillPointsPerBossWin, 0, 10);
        Range(nameof(MaxEquippedSkills), MaxEquippedSkills, 1, 8);
        Range(nameof(EventChancePerDay), EventChancePerDay, 0, 1);
        Range(nameof(EventFromHour), EventFromHour, 0, 23);
        Range(nameof(EventUntilHour), EventUntilHour, 1, 24);
        if (EventUntilHour <= EventFromHour) throw new DomainException("Event hours: from must be before until", "COMBAT_INVALID");
        if (CodexMilestones.Count > 10 || CodexMilestones.Any(m => m is < 1 or > 100)) throw new DomainException("Codex milestones 1-100", "COMBAT_INVALID");
        CodexReward.Validate("codexReward");
        if (DungeonEntriesPerDay.Any(kv => !DungeonRanks.IsKnown(kv.Key) || kv.Value is < 1 or > 50)) throw new DomainException("Dungeon entries: known class, 1-50", "COMBAT_INVALID");
        if (Exams.Count > HunterRanks.All.Count - 1) throw new DomainException("One exam per rank above E", "COMBAT_INVALID");
        foreach (var e in Exams)
        {
            if (!HunterRanks.IsKnown(e.Rank) || e.Rank == "E") throw new DomainException("Exam rank must be D-S", "COMBAT_INVALID");
            if (string.IsNullOrWhiteSpace(e.Boss) || e.MinLevel is < 1 or > 1000) throw new DomainException("Exam needs a boss and a level 1-1000", "COMBAT_INVALID");
            e.Requirement.Validate($"exam {e.Rank}");
            e.Reward.Validate($"exam {e.Rank}");
        }
        if (Exams.Select(e => e.Rank).Distinct().Count() != Exams.Count) throw new DomainException("One exam per rank", "COMBAT_INVALID");
        Range(nameof(RankBoostHours), RankBoostHours, 0, 168);
        Range(nameof(RankBoostFactor), RankBoostFactor, 1, 10);
        foreach (var p in RankPerks) p.Validate();
        if (RankPerks.Select(p => p.Rank).Distinct().Count() != RankPerks.Count) throw new DomainException("One perk set per rank", "COMBAT_INVALID");
    }
}
