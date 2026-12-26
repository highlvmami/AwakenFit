using AwakenFit.Domain.Catalog;

namespace AwakenFit.Domain.Workouts;

/// <summary>B1 — GPS route rules (anti-cheat and noise filtering).</summary>
public sealed record GpsSettings
{
    public int MaxPoints { get; init; } = 10_000;
    /// <summary>Points reported with a worse accuracy than this are dropped as noise.</summary>
    public double MaxAccuracyMeters { get; init; } = 50;
    /// <summary>Faster than the sport's limit for this long in a row → review (B7).</summary>
    public int SustainedSeconds { get; init; } = 30;
    /// <summary>A jump of at least this many metres within <see cref="TeleportSeconds"/> → review (impossible acceleration).</summary>
    public double TeleportMeters { get; init; } = 300;
    public int TeleportSeconds { get; init; } = 10;
    /// <summary>Slower than this does not count as moving time.</summary>
    public double MovingSpeedKmh { get; init; } = 1.5;
    /// <summary>The route must start within this many minutes of the workout start and end before its end (plus the same margin).</summary>
    public int ToleranceMinutes { get; init; } = 15;
    /// <summary>Climbs smaller than this are GPS noise.</summary>
    public double ElevationStepMeters { get; init; } = 3;
}

public enum WeatherKind { Storm, Rain, Snow, Heat, Cold, Wind }

/// <summary>I11 — a weather condition that rewards training outside in it.</summary>
public sealed record WeatherBonusSpec
{
    public string Key { get; init; } = "";
    public LocalizedText Name { get; init; } = new("");
    public string Icon { get; init; } = "🌧️";
    public WeatherKind Kind { get; init; }
    /// <summary>Rain: mm/h · Heat: °C at least · Cold: °C at most · Wind: km/h. Storm and Snow use the weather code.</summary>
    public double Threshold { get; init; }
    public int BonusXp { get; init; }
    public Dictionary<string, double> Stats { get; init; } = new();
}

public sealed record WeatherSettings
{
    public bool Enabled { get; init; } = true;
    public List<WeatherBonusSpec> Bonuses { get; init; } =
    [
        new() { Key = "storm-hunter", Name = new("Fırtına Avcısı", "Storm Hunter"), Icon = "⛈️", Kind = WeatherKind.Storm, BonusXp = 40,
            Stats = new() { ["WIL"] = 3 } },
        new() { Key = "snow-hunter", Name = new("Kar Avcısı", "Snow Hunter"), Icon = "❄️", Kind = WeatherKind.Snow, BonusXp = 30,
            Stats = new() { ["WIL"] = 2, ["END"] = 1 } },
        new() { Key = "rain-warrior", Name = new("Yağmur Savaşçısı", "Rain Warrior"), Icon = "🌧️", Kind = WeatherKind.Rain, Threshold = 0.5,
            BonusXp = 20, Stats = new() { ["WIL"] = 2 } },
        new() { Key = "ice-hunter", Name = new("Buz Avcısı", "Ice Hunter"), Icon = "🧊", Kind = WeatherKind.Cold, Threshold = 0, BonusXp = 25,
            Stats = new() { ["WIL"] = 2 } },
        new() { Key = "sun-warrior", Name = new("Güneş Savaşçısı", "Sun Warrior"), Icon = "☀️", Kind = WeatherKind.Heat, Threshold = 30,
            BonusXp = 20, Stats = new() { ["END"] = 2 } },
        new() { Key = "wind-rider", Name = new("Rüzgâr Binicisi", "Wind Rider"), Icon = "🌬️", Kind = WeatherKind.Wind, Threshold = 40,
            BonusXp = 15, Stats = new() { ["WIL"] = 1 } },
    ];
}

/// <summary>B2 — camera rep counting.</summary>
public sealed record CameraSettings
{
    /// <summary>Exercises the in-browser counter supports (MediaPipe Pose state machines).</summary>
    public List<string> Exercises { get; init; } = ["push-up", "bodyweight-squat"];
    /// <summary>Extra XP on the points of a camera-verified exercise (0.15 = +15%).</summary>
    public double VerifiedBonus { get; init; } = 0.15;
    /// <summary>Extra stat progress (WIL) per verified exercise.</summary>
    public double VerifiedWil { get; init; } = 0.5;
}

/// <summary>F2 — body measurements and progress photos.</summary>
public sealed record BodySettings
{
    public int MaxPhotosPerDay { get; init; } = 6;
    public int PhotoMaxDimension { get; init; } = 1600;
    public int PhotoJpegQuality { get; init; } = 85;
    public int MaxPhotoMegabytes { get; init; } = 12;
}

/// <summary>Stage 11 numbers (setting "advanced-training", Admin → Gelişmiş antrenman).</summary>
public sealed class AdvancedTrainingSettings
{
    public const string SettingKey = "advanced-training";

    public GpsSettings Gps { get; init; } = new();
    public WeatherSettings Weather { get; init; } = new();
    public CameraSettings Camera { get; init; } = new();
    public BodySettings Body { get; init; } = new();

    public void Validate()
    {
        static void Range(string name, double v, double min, double max)
        {
            if (double.IsNaN(v) || v < min || v > max) throw new DomainException($"{name} must be between {min} and {max}", "ADVANCED_INVALID");
        }

        Range("gps.maxPoints", Gps.MaxPoints, 10, 100_000);
        Range("gps.maxAccuracyMeters", Gps.MaxAccuracyMeters, 5, 1000);
        Range("gps.sustainedSeconds", Gps.SustainedSeconds, 1, 3600);
        Range("gps.teleportMeters", Gps.TeleportMeters, 10, 100_000);
        Range("gps.teleportSeconds", Gps.TeleportSeconds, 1, 600);
        Range("gps.movingSpeedKmh", Gps.MovingSpeedKmh, 0, 20);
        Range("gps.toleranceMinutes", Gps.ToleranceMinutes, 0, 240);
        Range("gps.elevationStepMeters", Gps.ElevationStepMeters, 0, 50);

        if (Weather.Bonuses.Count > 20) throw new DomainException("At most 20 weather bonuses", "ADVANCED_INVALID");
        foreach (var w in Weather.Bonuses)
        {
            if (w.Key.Length is < 2 or > 40 || !w.Key.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
                throw new DomainException("weather.bonuses: keys are 2-40 characters of a-z, 0-9 and '-'", "ADVANCED_INVALID");
            Range($"weather.bonuses[{w.Key}].bonusXp", w.BonusXp, 0, 10_000);
            Range($"weather.bonuses[{w.Key}].threshold", w.Threshold, -80, 500);
            foreach (var (stat, v) in w.Stats)
            {
                if (!Progression.StatMap.Codes.Contains(stat)) throw new DomainException($"Unknown stat {stat}", "ADVANCED_INVALID");
                Range($"weather.bonuses[{w.Key}].stats.{stat}", v, 0, 100);
            }
        }
        if (Weather.Bonuses.Select(b => b.Key).Distinct().Count() != Weather.Bonuses.Count)
            throw new DomainException("Weather bonus keys must be unique", "ADVANCED_INVALID");

        if (Camera.Exercises.Count > 50 || Camera.Exercises.Any(string.IsNullOrWhiteSpace))
            throw new DomainException("camera.exercises: up to 50 exercise keys", "ADVANCED_INVALID");
        Range("camera.verifiedBonus", Camera.VerifiedBonus, 0, 2);
        Range("camera.verifiedWil", Camera.VerifiedWil, 0, 100);

        Range("body.maxPhotosPerDay", Body.MaxPhotosPerDay, 1, 100);
        Range("body.photoMaxDimension", Body.PhotoMaxDimension, 256, 4096);
        Range("body.photoJpegQuality", Body.PhotoJpegQuality, 40, 100);
        Range("body.maxPhotoMegabytes", Body.MaxPhotoMegabytes, 1, 50);
    }
}
