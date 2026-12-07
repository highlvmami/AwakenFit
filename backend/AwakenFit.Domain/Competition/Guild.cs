namespace AwakenFit.Domain.Competition;

public enum GuildRole { Member, Officer, Leader }

/// <summary>Open guilds take anyone; request guilds need a leader or officer to approve.</summary>
public enum GuildJoinPolicy { Open, Request }

/// <summary>D2 — a guild. Its XP is what its members earned from workouts while they were in it.</summary>
public class Guild
{
    public const int NameMin = 3;
    public const int NameMax = 24;
    public const int TagMin = 2;
    public const int TagMax = 5;
    public const int DescriptionMax = 300;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; } = string.Empty;
    /// <summary>Upper-cased name, unique (case-insensitive search and uniqueness).</summary>
    public string NormalizedName { get; private set; } = string.Empty;
    public string Tag { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Icon { get; private set; } = "🛡️";
    public GuildJoinPolicy JoinPolicy { get; private set; }
    /// <summary>Optional minimum hunter level to join.</summary>
    public int MinLevel { get; private set; } = 1;
    public Guid LeaderId { get; private set; }
    /// <summary>XP of members who left, so the guild keeps its level.</summary>
    public long ArchivedXp { get; private set; }
    /// <summary>Total of current contributions plus <see cref="ArchivedXp"/>; refreshed when members train.</summary>
    public long TotalXp { get; private set; }
    public Guid ConversationId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private Guild() { }

    public static Guild Create(Guid leaderId, string name, string tag, string? description, string? icon, GuildJoinPolicy policy, int minLevel,
        DateTimeOffset now)
    {
        var g = new Guild { LeaderId = leaderId, CreatedAt = now };
        g.Update(name, tag, description, icon, policy, minLevel, now);
        return g;
    }

    /// <summary>L4 — the guild's chat room (created right after the guild).</summary>
    public void AttachConversation(Guid conversationId) => ConversationId = conversationId;

    public void Update(string name, string tag, string? description, string? icon, GuildJoinPolicy policy, int minLevel, DateTimeOffset now)
    {
        var n = (name ?? "").Trim();
        if (n.Length is < NameMin or > NameMax || n.Any(char.IsControl))
            throw new DomainException($"Guild name must be {NameMin}-{NameMax} characters", "GUILD_NAME_INVALID");
        var t = (tag ?? "").Trim().ToUpperInvariant();
        if (t.Length is < TagMin or > TagMax || !t.All(char.IsLetterOrDigit))
            throw new DomainException($"Guild tag must be {TagMin}-{TagMax} letters or digits", "GUILD_TAG_INVALID");
        var d = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (d is { Length: > DescriptionMax }) throw new DomainException($"Description must be at most {DescriptionMax} characters", "GUILD_INVALID");
        var i = string.IsNullOrWhiteSpace(icon) ? "🛡️" : icon.Trim();
        if (i.Length > 16) throw new DomainException("Icon is too long", "GUILD_INVALID");
        if (minLevel is < 1 or > 1000) throw new DomainException("Minimum level must be 1-1000", "GUILD_INVALID");
        Name = n;
        NormalizedName = Normalize(n);
        Tag = t;
        Description = d;
        Icon = i;
        JoinPolicy = policy;
        MinLevel = minLevel;
        UpdatedAt = now;
    }

    /// <summary>Case-insensitive in Turkish and English alike: ı/İ are folded first ("Avcıları" = "AVCILARI").</summary>
    public static string Normalize(string name) => name.Trim().Replace('ı', 'i').Replace('İ', 'I').ToUpperInvariant();

    public void SetLeader(Guid userId, DateTimeOffset now)
    {
        LeaderId = userId;
        UpdatedAt = now;
    }

    public void Archive(long xp) => ArchivedXp += Math.Max(0, xp);

    public void SetTotal(long currentContributions) => TotalXp = ArchivedXp + Math.Max(0, currentContributions);
}

public class GuildMember
{
    public Guid GuildId { get; private set; }
    /// <summary>A user is in at most one guild (primary key).</summary>
    public Guid UserId { get; private set; }
    public GuildRole Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
    /// <summary>Workout XP earned since joining (recomputed from the ledger, so removed workouts drop out).</summary>
    public long ContributedXp { get; private set; }

    private GuildMember() { }

    public static GuildMember Create(Guid guildId, Guid userId, GuildRole role, DateTimeOffset now) =>
        new() { GuildId = guildId, UserId = userId, Role = role, JoinedAt = now };

    public void SetRole(GuildRole role) => Role = role;

    public bool SetContribution(long xp)
    {
        var v = Math.Max(0, xp);
        if (v == ContributedXp) return false;
        ContributedXp = v;
        return true;
    }

    public bool CanManage => Role is GuildRole.Leader or GuildRole.Officer;
}

public enum GuildRequestStatus { Pending, Accepted, Declined, Cancelled }

/// <summary>A request to join a <see cref="GuildJoinPolicy.Request"/> guild.</summary>
public class GuildJoinRequest
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid GuildId { get; private set; }
    public Guid UserId { get; private set; }
    public GuildRequestStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public Guid? DecidedBy { get; private set; }

    private GuildJoinRequest() { }

    public static GuildJoinRequest Create(Guid guildId, Guid userId, DateTimeOffset now) =>
        new() { GuildId = guildId, UserId = userId, Status = GuildRequestStatus.Pending, CreatedAt = now };

    public void Decide(GuildRequestStatus status, Guid? by, DateTimeOffset now)
    {
        if (Status != GuildRequestStatus.Pending) throw new DomainException("This request was already answered", "GUILD_REQUEST_CLOSED");
        if (status == GuildRequestStatus.Pending) throw new DomainException("Choose a decision", "GUILD_INVALID");
        Status = status;
        DecidedBy = by;
        DecidedAt = now;
    }
}

/// <summary>Guild levels, member limits and role rules.</summary>
public static class GuildRules
{
    /// <summary>Total XP needed to reach <paramref name="level"/> (level 1 needs 0).</summary>
    public static long XpForLevel(int level, GuildSettings s)
    {
        double total = 0;
        for (var n = 2; n <= level; n++) total += s.LevelBaseXp * Math.Pow(n - 1, s.LevelExponent);
        return (long)Math.Round(total);
    }

    public static (int Level, long IntoLevel, long ForNext) Level(long totalXp, GuildSettings s)
    {
        var level = 1;
        while (level < s.MaxLevel && totalXp >= XpForLevel(level + 1, s)) level++;
        var start = XpForLevel(level, s);
        var next = level >= s.MaxLevel ? 0 : XpForLevel(level + 1, s) - start;
        return (level, totalXp - start, next);
    }

    public static int MemberLimit(int level, GuildSettings s) => s.MaxMembers + (level - 1) * s.MembersPerLevel;

    /// <summary>Who may change whose role or remove them: the leader anyone, an officer only plain members.</summary>
    public static bool CanActOn(GuildRole actor, GuildRole target) => actor switch
    {
        GuildRole.Leader => target != GuildRole.Leader,
        GuildRole.Officer => target == GuildRole.Member,
        _ => false,
    };

    /// <summary>When the leader leaves: the longest-serving officer, else the longest-serving member.</summary>
    public static GuildMember? Successor(IEnumerable<GuildMember> others) =>
        others.OrderByDescending(m => m.Role).ThenBy(m => m.JoinedAt).FirstOrDefault();

    /// <summary>Weekly guild quest target for the current member count.</summary>
    public static double QuestTarget(GuildQuestSpec spec, int members) => Math.Round(spec.PerMember * Math.Max(1, members), 1);
}
