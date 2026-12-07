namespace AwakenFit.Domain.Workouts;

/// <summary>One GPS fix: degrees, Unix time in milliseconds, optional altitude (m) and horizontal accuracy (m).</summary>
public sealed record GpsPoint(double Lat, double Lng, long T, double? Alt = null, double? Acc = null);

/// <summary>What a route says about the workout.</summary>
public sealed record RouteStats(
    double DistanceMeters,
    int MovingSeconds,
    double MaxSpeedKmh,
    double ElevationGainMeters,
    int PointCount,
    string? FlagReason); // B7 reason when the route looks impossible (vehicle, teleport), else null

public static class GpsReasons
{
    public const string ImpossibleSpeed = "gps-impossible-speed";
    public const string Teleport = "gps-teleport";
}

/// <summary>B1 — pure route maths: validation, distance (haversine), moving time, max speed, climb and anti-cheat.</summary>
public static class GpsRoutes
{
    private const double EarthRadius = 6_371_000;

    public static double Haversine(double lat1, double lng1, double lat2, double lng2)
    {
        static double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLng = Rad(lng2 - lng1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * EarthRadius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>Refuses routes that do not belong to the workout. Returns the clean, time-ordered points.</summary>
    public static List<GpsPoint> Clean(IReadOnlyList<GpsPoint> raw, DateTimeOffset startedAt, int durationSeconds, GpsSettings s)
    {
        if (raw.Count < 2) throw new DomainException("A route needs at least two points", "ROUTE_INVALID");
        if (raw.Count > s.MaxPoints) throw new DomainException($"A route can have at most {s.MaxPoints} points", "ROUTE_TOO_LONG");
        if (raw.Any(p => double.IsNaN(p.Lat) || double.IsNaN(p.Lng) || p.Lat is < -90 or > 90 || p.Lng is < -180 or > 180))
            throw new DomainException("Route points must be valid coordinates", "ROUTE_INVALID");

        var tolerance = TimeSpan.FromMinutes(s.ToleranceMinutes);
        var from = (startedAt - tolerance).ToUnixTimeMilliseconds();
        var to = (startedAt.AddSeconds(durationSeconds) + tolerance).ToUnixTimeMilliseconds();
        if (raw.Any(p => p.T < from || p.T > to))
            throw new DomainException("The route does not match the workout's time", "ROUTE_TIME_MISMATCH");

        return raw.Where(p => p.Acc is null || p.Acc <= s.MaxAccuracyMeters)
            .GroupBy(p => p.T).Select(g => g.First())
            .OrderBy(p => p.T)
            .Select(p => p with { Lat = Math.Round(p.Lat, 6), Lng = Math.Round(p.Lng, 6), Alt = p.Alt is { } a ? Math.Round(a, 1) : null })
            .ToList();
    }

    /// <summary>
    /// Distance, moving time, max speed and climb of cleaned points. A route faster than <paramref name="maxSpeedKmh"/> for
    /// <see cref="GpsSettings.SustainedSeconds"/> in a row, or one that jumps <see cref="GpsSettings.TeleportMeters"/> within
    /// <see cref="GpsSettings.TeleportSeconds"/>, gets a review reason (B7).
    /// </summary>
    public static RouteStats Analyze(IReadOnlyList<GpsPoint> points, double maxSpeedKmh, GpsSettings s)
    {
        double distance = 0, moving = 0, maxSpeed = 0, climb = 0, overLimit = 0;
        string? flag = null;
        double? altRef = points.FirstOrDefault(p => p.Alt is not null)?.Alt;

        for (var i = 1; i < points.Count; i++)
        {
            var a = points[i - 1];
            var b = points[i];
            var dt = (b.T - a.T) / 1000.0;
            if (dt <= 0) continue;
            var d = Haversine(a.Lat, a.Lng, b.Lat, b.Lng);
            var kmh = d / dt * 3.6;
            distance += d;
            if (kmh >= s.MovingSpeedKmh) moving += dt;
            // One-second spikes are GPS noise; speed counts over segments of at least two seconds.
            if (dt >= 2) maxSpeed = Math.Max(maxSpeed, kmh);

            if (d >= s.TeleportMeters && dt <= s.TeleportSeconds) flag ??= GpsReasons.Teleport;
            overLimit = kmh > maxSpeedKmh ? overLimit + dt : 0;
            if (overLimit >= s.SustainedSeconds) flag ??= GpsReasons.ImpossibleSpeed;

            if (b.Alt is { } alt && altRef is { } r)
            {
                var diff = alt - r;
                if (diff >= s.ElevationStepMeters) { climb += diff; altRef = alt; }
                else if (diff <= -s.ElevationStepMeters) altRef = alt;
            }
            else if (b.Alt is not null) altRef = b.Alt;
        }
        return new RouteStats(Math.Round(distance, 1), (int)Math.Round(moving), Math.Round(maxSpeed, 1), Math.Round(climb, 1), points.Count, flag);
    }
}

/// <summary>B1 — a workout's recorded route. Visible to its owner only (and staff reviewing a flagged workout).</summary>
public class WorkoutRoute
{
    public Guid WorkoutId { get; private set; }
    public Guid UserId { get; private set; }
    public List<GpsPoint> Points { get; private set; } = new();
    public int PointCount { get; private set; }
    public double DistanceMeters { get; private set; }
    public int MovingSeconds { get; private set; }
    public double MaxSpeedKmh { get; private set; }
    public double ElevationGainMeters { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private WorkoutRoute() { }

    public static WorkoutRoute Create(Guid workoutId, Guid userId, List<GpsPoint> points, RouteStats stats, DateTimeOffset now)
    {
        var r = new WorkoutRoute { WorkoutId = workoutId, UserId = userId, CreatedAt = now };
        r.Replace(points, stats);
        return r;
    }

    public void Replace(List<GpsPoint> points, RouteStats stats)
    {
        Points = points;
        PointCount = stats.PointCount;
        DistanceMeters = stats.DistanceMeters;
        MovingSeconds = stats.MovingSeconds;
        MaxSpeedKmh = stats.MaxSpeedKmh;
        ElevationGainMeters = stats.ElevationGainMeters;
    }
}
