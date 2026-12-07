namespace AwakenFit.Domain.Workouts;

/// <summary>
/// I11 — the weather at the workout's place and hour (WMO weather code, °C, mm/h, km/h). Only these values are kept; the
/// location used to look them up is not stored.
/// </summary>
public sealed record WeatherSnapshot(int Code, double TemperatureC, double PrecipitationMm, double WindKmh, DateTimeOffset At);

public static class WeatherBonuses
{
    public static bool Matches(WeatherSnapshot w, WeatherBonusSpec s) => s.Kind switch
    {
        WeatherKind.Storm => w.Code is >= 95 and <= 99,
        WeatherKind.Snow => w.Code is >= 71 and <= 77 or 85 or 86,
        WeatherKind.Rain => w.Code is >= 51 and <= 67 or >= 80 and <= 82 || w.PrecipitationMm >= Math.Max(0.1, s.Threshold),
        WeatherKind.Heat => w.TemperatureC >= s.Threshold,
        WeatherKind.Cold => w.TemperatureC <= s.Threshold,
        WeatherKind.Wind => w.WindKmh >= s.Threshold,
        _ => false,
    };

    /// <summary>The single best bonus for the weather (highest XP), or null. Bonuses do not stack.</summary>
    public static WeatherBonusSpec? Pick(WeatherSnapshot? w, IEnumerable<WeatherBonusSpec> specs) =>
        w is null ? null : specs.Where(s => Matches(w, s)).OrderByDescending(s => s.BonusXp).ThenBy(s => s.Key).FirstOrDefault();
}
