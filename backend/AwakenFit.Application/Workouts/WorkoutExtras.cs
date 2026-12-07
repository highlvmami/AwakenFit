using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Workouts;

/// <summary>I11 — looks up the weather of a place and hour (Open-Meteo). Returns null when it cannot (offline, no data).</summary>
public interface IWeatherService
{
    Task<WeatherSnapshot?> GetAsync(double lat, double lng, DateTimeOffset at, CancellationToken ct = default);
}

/// <summary>What <see cref="IWorkoutExtras.PrepareAsync"/> decided before the workout is built.</summary>
public sealed record PreparedExtras(WorkoutInput Input, AdvancedTrainingSettings Settings, List<GpsPoint>? Points, RouteStats? Stats, bool RemoveRoute);

/// <summary>Stage 11 steps around saving a workout: GPS route (B1), camera verification (B2) and weather (I11).</summary>
public interface IWorkoutExtras
{
    /// <summary>Validates camera counts and the route; a route's distance replaces the typed one.</summary>
    Task<PreparedExtras> PrepareAsync(SaveWorkoutRequest request, WorkoutInput input, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises,
        WorkoutRoute? existing, CancellationToken ct = default);

    /// <summary>Stores or removes the route, flags impossible routes (B7) and looks up the weather. Changes are saved by the caller.</summary>
    Task ApplyAsync(Workout workout, Sport sport, SaveWorkoutRequest request, PreparedExtras prepared, WorkoutRoute? existing, bool timeChanged,
        DateTimeOffset now, CancellationToken ct = default);

    Task<RouteDto> RouteAsync(Guid workoutId, Guid? ownerId, CancellationToken ct = default);
}

public sealed class WorkoutExtras(IAppDbContext db, ISystemSettingsService settings, IWeatherService weather) : IWorkoutExtras
{
    public async Task<PreparedExtras> PrepareAsync(SaveWorkoutRequest r, WorkoutInput input, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises,
        WorkoutRoute? existing, CancellationToken ct = default)
    {
        var s = await settings.GetAdvancedTrainingAsync(ct);

        // B2 — only exercises the in-browser counter knows can carry a camera count.
        foreach (var e in r.Exercises ?? [])
            if (e.CameraReps is not null && (!exercises.TryGetValue(e.ExerciseId, out var def) || !s.Camera.Exercises.Contains(def.Key)))
                throw new DomainException("The camera cannot count this exercise", "CAMERA_NOT_SUPPORTED");

        // B1 — route.
        if (r.Route is { Count: > 0 } raw)
        {
            if (!sport.TracksDistance) throw new DomainException("This sport does not record a route", "ROUTE_NOT_SUPPORTED");
            var balance = await settings.GetGameBalanceAsync(ct);
            var points = GpsRoutes.Clean(raw, input.StartedAt, input.DurationSeconds, s.Gps);
            if (points.Count < 2) throw new DomainException("The route has too few accurate points", "ROUTE_INVALID");
            var stats = GpsRoutes.Analyze(points, sport.MaxSpeedKmh ?? balance.AntiCheat.DefaultMaxSpeedKmh, s.Gps);
            return new PreparedExtras(input with { DistanceMeters = stats.DistanceMeters }, s, points, stats, false);
        }
        if (r.Route is { Count: 0 }) return new PreparedExtras(input, s, null, null, true);
        // No route sent on an edit: the recorded distance stays.
        return existing is null ? new PreparedExtras(input, s, null, null, false)
            : new PreparedExtras(input with { DistanceMeters = existing.DistanceMeters }, s, null, null, false);
    }

    public async Task ApplyAsync(Workout w, Sport sport, SaveWorkoutRequest r, PreparedExtras p, WorkoutRoute? existing, bool timeChanged,
        DateTimeOffset now, CancellationToken ct = default)
    {
        // B1
        if (p.Points is not null && p.Stats is not null)
        {
            if (existing is not null) existing.Replace(p.Points, p.Stats);
            else db.WorkoutRoutes.Add(WorkoutRoute.Create(w.Id, w.UserId, p.Points, p.Stats, now));
            w.SetRoute(p.Stats.DistanceMeters);
            if (p.Stats.FlagReason is { } reason && w.ReviewStatus == ReviewStatus.Approved) w.FlagForReview(reason);
        }
        else if (p.RemoveRoute)
        {
            if (existing is not null) db.WorkoutRoutes.Remove(existing);
            w.SetRoute(null);
        }
        else if (existing is not null) w.SetRoute(existing.DistanceMeters);

        // I11 — outdoor sports only; the location is used for the lookup and dropped.
        if (!p.Settings.Weather.Enabled || !sport.IsOutdoor)
        {
            w.SetWeather(null, null);
            return;
        }
        GpsPoint? first = p.Points?.FirstOrDefault() ?? (p.RemoveRoute ? null : existing?.Points.FirstOrDefault());
        (double Lat, double Lng)? place = r.WeatherAt is { } at ? (at.Lat, at.Lng) : first is not null ? (first.Lat, first.Lng) : null;
        if (place is { } loc && (w.Weather is null || timeChanged || r.WeatherAt is not null || p.Points is not null))
        {
            if (loc.Lat is < -90 or > 90 || loc.Lng is < -180 or > 180) throw new DomainException("Invalid location", "WEATHER_INVALID");
            var snapshot = await weather.GetAsync(Math.Round(loc.Lat, 2), Math.Round(loc.Lng, 2), w.StartedAt.AddSeconds(w.DurationSeconds / 2.0), ct);
            if (snapshot is not null) w.SetWeather(snapshot, WeatherBonuses.Pick(snapshot, p.Settings.Weather.Bonuses)?.Key);
        }
        else if (place is null && timeChanged) w.SetWeather(null, null);
    }

    public async Task<RouteDto> RouteAsync(Guid workoutId, Guid? ownerId, CancellationToken ct = default)
    {
        var route = await db.WorkoutRoutes.AsNoTracking().FirstOrDefaultAsync(x => x.WorkoutId == workoutId && (ownerId == null || x.UserId == ownerId), ct)
            ?? throw new NotFoundException("Route not found");
        double? pace = route.DistanceMeters >= 10 && route.MovingSeconds > 0 ? Math.Round(route.MovingSeconds / (route.DistanceMeters / 1000), 1) : null;
        double? speed = route.MovingSeconds > 0 ? Math.Round(route.DistanceMeters / route.MovingSeconds * 3.6, 1) : null;
        return new RouteDto(route.WorkoutId, route.Points, route.DistanceMeters, route.MovingSeconds, route.MaxSpeedKmh, route.ElevationGainMeters, pace, speed);
    }
}
