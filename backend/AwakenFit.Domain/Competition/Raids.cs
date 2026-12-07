using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Domain.Competition;

public enum BossFightStatus { Active, Defeated, Expired }

/// <summary>
/// D5 — a guild raid. Members' workouts logged inside the window deal damage (workout XP × damage factor). The damage is
/// recomputed from the progression ledger, so a deleted or rejected workout takes its damage back while the raid runs.
/// </summary>
public class GuildRaid
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid GuildId { get; private set; }
    public string BossKey { get; private set; } = string.Empty;
    public LocalizedText Name { get; private set; } = new("");
    public string Icon { get; private set; } = "🐉";
    public double MaxHp { get; private set; }
    public double Damage { get; private set; }
    public double DamagePerXp { get; private set; } = 1;
    /// <summary>Copied from the boss when the raid starts, so later admin edits do not change a running raid.</summary>
    public Reward Reward { get; private set; } = new();
    public Guid StartedBy { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public BossFightStatus Status { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    private GuildRaid() { }

    public static GuildRaid Start(Guid guildId, RaidBossSpec boss, int members, double damagePerXp, Guid by, DateTimeOffset now) => new()
    {
        GuildId = guildId, BossKey = boss.Key, Name = boss.Name, Icon = boss.Icon, MaxHp = Math.Round(boss.HpPerMember * Math.Max(1, members)),
        DamagePerXp = damagePerXp, Reward = boss.Reward, StartedBy = by, StartsAt = now, EndsAt = now.AddHours(boss.DurationHours),
        Status = BossFightStatus.Active,
    };

    public double Hp => Math.Max(0, MaxHp - Damage);

    /// <summary>Sets the total damage while the raid runs; returns true when this call finished it.</summary>
    public bool Track(double totalDamage, DateTimeOffset now)
    {
        if (Status != BossFightStatus.Active) return false;
        Damage = Math.Round(Math.Max(0, totalDamage), 1);
        if (Damage >= MaxHp)
        {
            Status = BossFightStatus.Defeated;
            FinishedAt = now;
            return true;
        }
        return Expire(now);
    }

    public bool Expire(DateTimeOffset now)
    {
        if (Status != BossFightStatus.Active || now < EndsAt) return false;
        Status = BossFightStatus.Expired;
        FinishedAt = now;
        return true;
    }
}

public class RaidContribution
{
    public Guid RaidId { get; private set; }
    public Guid UserId { get; private set; }
    public double Damage { get; private set; }
    public int Workouts { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private RaidContribution() { }

    public static RaidContribution Create(Guid raidId, Guid userId) => new() { RaidId = raidId, UserId = userId };

    public bool Set(double damage, int workouts, DateTimeOffset now)
    {
        var d = Math.Round(Math.Max(0, damage), 1);
        if (d == Damage && workouts == Workouts) return false;
        Damage = d;
        Workouts = workouts;
        UpdatedAt = now;
        return true;
    }
}

/// <summary>
/// J7 — a server-wide boss with a time limit. Every hunter's workouts in the window count as shared damage; the HP bar is
/// pushed live to everyone over SignalR.
/// </summary>
public class WorldBoss
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public LocalizedText Name { get; private set; } = new("");
    public LocalizedText Description { get; private set; } = new("");
    public string Icon { get; private set; } = "🌋";
    public double MaxHp { get; private set; }
    public double Damage { get; private set; }
    public double DamagePerXp { get; private set; } = 1;
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public BossFightStatus Status { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }
    /// <summary>Rewards were handed out (once).</summary>
    public bool Settled { get; private set; }
    /// <summary>Everyone was told it appeared (once, when it starts).</summary>
    public DateTimeOffset? AnnouncedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private WorldBoss() { }

    public static WorldBoss Create(LocalizedText name, LocalizedText description, string icon, double maxHp, double damagePerXp, DateTimeOffset startsAt,
        DateTimeOffset endsAt, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name.Tr) || name.Tr.Length > 60) throw new DomainException("Name is required (max 60)", "WORLD_BOSS_INVALID");
        if (maxHp is < 1 or > 1_000_000_000) throw new DomainException("HP must be 1-1,000,000,000", "WORLD_BOSS_INVALID");
        if (endsAt <= startsAt || endsAt - startsAt > TimeSpan.FromDays(31)) throw new DomainException("A world boss lasts up to 31 days", "WORLD_BOSS_INVALID");
        if (endsAt <= now) throw new DomainException("The end must be in the future", "WORLD_BOSS_INVALID");
        return new WorldBoss
        {
            Name = name, Description = description, Icon = string.IsNullOrWhiteSpace(icon) ? "🌋" : icon.Trim()[..Math.Min(icon.Trim().Length, 16)],
            MaxHp = Math.Round(maxHp), DamagePerXp = damagePerXp, StartsAt = startsAt, EndsAt = endsAt, Status = BossFightStatus.Active, CreatedAt = now,
        };
    }

    public double Hp => Math.Max(0, MaxHp - Damage);

    public bool IsRunning(DateTimeOffset now) => Status == BossFightStatus.Active && now >= StartsAt && now < EndsAt;

    public bool Track(double totalDamage, DateTimeOffset now)
    {
        if (Status != BossFightStatus.Active) return false;
        Damage = Math.Round(Math.Max(0, totalDamage), 1);
        if (Damage >= MaxHp)
        {
            Status = BossFightStatus.Defeated;
            FinishedAt = now;
            return true;
        }
        return Expire(now);
    }

    public bool Expire(DateTimeOffset now)
    {
        if (Status != BossFightStatus.Active || now < EndsAt) return false;
        Status = BossFightStatus.Expired;
        FinishedAt = now;
        return true;
    }

    /// <summary>Admin stops it early; it counts as expired.</summary>
    public void Cancel(DateTimeOffset now)
    {
        if (Status != BossFightStatus.Active) return;
        Status = BossFightStatus.Expired;
        FinishedAt = now;
        EndsAt = now < EndsAt ? now : EndsAt;
    }

    public void MarkSettled() => Settled = true;

    public void MarkAnnounced(DateTimeOffset now) => AnnouncedAt ??= now;
}

public class WorldBossContribution
{
    public Guid BossId { get; private set; }
    public Guid UserId { get; private set; }
    public double Damage { get; private set; }
    public int Workouts { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private WorldBossContribution() { }

    public static WorldBossContribution Create(Guid bossId, Guid userId) => new() { BossId = bossId, UserId = userId };

    public bool Set(double damage, int workouts, DateTimeOffset now)
    {
        var d = Math.Round(Math.Max(0, damage), 1);
        if (d == Damage && workouts == Workouts) return false;
        Damage = d;
        Workouts = workouts;
        UpdatedAt = now;
        return true;
    }
}

public static class RaidRules
{
    /// <summary>
    /// A contributor's reward multiple: their damage over the average damage of the contributors, kept between the limits.
    /// Equal work gives 1×; carrying the raid gives up to the maximum; a token hit still gets the minimum.
    /// </summary>
    public static double Scale(double damage, IReadOnlyCollection<double> allDamage, double min, double max)
    {
        var dealt = allDamage.Where(d => d > 0).ToList();
        if (damage <= 0 || dealt.Count == 0) return 0;
        var avg = dealt.Average();
        return Math.Round(Math.Clamp(damage / avg, min, max), 2);
    }

    /// <summary>Damage of a workout: its XP times the boss's factor.</summary>
    public static double DamageOf(long xp, double damagePerXp) => Math.Round(Math.Max(0, xp) * damagePerXp, 1);

    /// <summary>Ids of the top <paramref name="count"/> damage dealers (ties broken by who got there first).</summary>
    public static IReadOnlyList<Guid> Top(IEnumerable<(Guid UserId, double Damage, DateTimeOffset At)> rows, int count) =>
        rows.Where(r => r.Damage > 0).OrderByDescending(r => r.Damage).ThenBy(r => r.At).Take(Math.Max(0, count)).Select(r => r.UserId).ToList();
}
