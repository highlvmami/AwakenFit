namespace AwakenFit.Domain.Competition;

public enum LeagueKind { School, City }

/// <summary>L6 — a school or a city users can pick on their profile; the list is managed in the admin panel.</summary>
public class League
{
    public const int NameMax = 80;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public LeagueKind Kind { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    /// <summary>For schools: the city they are in (optional).</summary>
    public Guid? CityId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }

    private League() { }

    public static League Create(LeagueKind kind, string name, Guid? cityId, DateTimeOffset now)
    {
        var l = new League { Kind = kind, CreatedAt = now };
        l.Update(name, cityId, true);
        return l;
    }

    public void Update(string name, Guid? cityId, bool active)
    {
        var n = (name ?? "").Trim();
        if (n.Length is < 2 or > NameMax) throw new DomainException($"Name must be 2-{NameMax} characters", "LEAGUE_INVALID");
        Name = n;
        NormalizedName = n.ToUpperInvariant();
        CityId = Kind == LeagueKind.School ? cityId : null;
        IsActive = active;
    }
}

/// <summary>A user's Stage 10 profile: the school and city they chose (both optional) and when they last left a guild.</summary>
public class UserAffiliation
{
    public Guid UserId { get; private set; }
    public Guid? SchoolId { get; private set; }
    public Guid? CityId { get; private set; }
    /// <summary>D2 — leaving starts a short cooldown before joining another guild.</summary>
    public DateTimeOffset? LastGuildLeftAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserAffiliation() { }

    public static UserAffiliation Create(Guid userId, DateTimeOffset now) => new() { UserId = userId, UpdatedAt = now };

    public void Set(Guid? schoolId, Guid? cityId, DateTimeOffset now)
    {
        SchoolId = schoolId;
        CityId = cityId;
        UpdatedAt = now;
    }

    public void LeftGuild(DateTimeOffset now)
    {
        LastGuildLeftAt = now;
        UpdatedAt = now;
    }
}

public enum LeaderboardCategory { Xp, DistanceKm, PushUps, Pvp }

public enum LeaderboardPeriod { Week, Month, AllTime }

public enum LeaderboardScope { Global, Friends, Guild, School, City }

public static class Leaderboards
{
    /// <summary>D3 — the UTC window of a period: the ISO week from Monday, the calendar month, or everything.</summary>
    public static (DateTimeOffset? From, DateTimeOffset? To) Window(LeaderboardPeriod period, DateTimeOffset now)
    {
        var day = DateOnly.FromDateTime(now.UtcDateTime);
        switch (period)
        {
            case LeaderboardPeriod.Week:
            {
                var start = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
                var from = new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                return (from, from.AddDays(7));
            }
            case LeaderboardPeriod.Month:
            {
                var from = new DateTimeOffset(day.Year, day.Month, 1, 0, 0, 0, TimeSpan.Zero);
                return (from, from.AddMonths(1));
            }
            default:
                return (null, null);
        }
    }

    /// <summary>Standard competition ranking (1, 2, 2, 4) of the values, highest first; zeros are left out.</summary>
    public static IReadOnlyList<(Guid UserId, double Value, int Rank)> Rank(IEnumerable<(Guid UserId, double Value)> values)
    {
        var sorted = values.Where(v => v.Value > 0).OrderByDescending(v => v.Value).ThenBy(v => v.UserId).ToList();
        var list = new List<(Guid, double, int)>(sorted.Count);
        for (var i = 0; i < sorted.Count; i++)
        {
            var rank = i > 0 && sorted[i].Value == sorted[i - 1].Value ? list[i - 1].Item3 : i + 1;
            list.Add((sorted[i].UserId, sorted[i].Value, rank));
        }
        return list;
    }
}
