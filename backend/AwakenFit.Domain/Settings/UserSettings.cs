namespace AwakenFit.Domain.Settings;

public enum WeightUnit { Kg, Lb }
public enum DistanceUnit { Km, Mi }

/// <summary>Per-user preferences: units (I10), plate set for the plate calculator (I3), rest overrides (I1).</summary>
public class UserSettings
{
    public static readonly double[] DefaultPlatesKg = [25, 20, 15, 10, 5, 2.5, 1.25];

    public Guid UserId { get; private set; }
    public WeightUnit WeightUnit { get; private set; } = WeightUnit.Kg;
    public DistanceUnit DistanceUnit { get; private set; } = DistanceUnit.Km;
    public double BarWeightKg { get; private set; } = 20;
    public List<double> AvailablePlatesKg { get; private set; } = DefaultPlatesKg.ToList();
    public int DefaultRestSeconds { get; private set; } = 90;
    /// <summary>Exercise id → rest seconds.</summary>
    public Dictionary<string, int> RestOverrides { get; private set; } = new();
    public bool RestSound { get; private set; } = true;
    public bool RestVibration { get; private set; } = true;
    public string? TimeZoneId { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>G4/G5/M10 — null until the user changes something; the admin defaults apply until then.</summary>
    public UiPreferences? Ui { get; private set; }
    /// <summary>G6 — when the Awakening onboarding was finished or skipped.</summary>
    public DateTimeOffset? OnboardingCompletedAt { get; private set; }
    public DateTimeOffset? HealthNoticeAcceptedAt { get; private set; }
    /// <summary>G2/N1/N2 — notification choices.</summary>
    public Notifications.NotificationPreferences Notifications { get; private set; } = new();

    private UserSettings() { }

    public static UserSettings CreateDefault(Guid userId, DateTimeOffset now) => new() { UserId = userId, UpdatedAt = now };

    public void Update(WeightUnit weightUnit, DistanceUnit distanceUnit, double barWeightKg, IEnumerable<double> platesKg,
        int defaultRestSeconds, IReadOnlyDictionary<string, int>? restOverrides, bool restSound, bool restVibration,
        string? timeZoneId, DateTimeOffset now)
    {
        if (barWeightKg is < 0 or > 50) throw new DomainException("Bar weight must be 0-50 kg");
        var plates = platesKg.Select(p => Math.Round(p, 3)).Distinct().OrderByDescending(p => p).ToList();
        if (plates.Count is 0 or > 15 || plates.Any(p => p is <= 0 or > 50)) throw new DomainException("Plates must be 1-15 values between 0 and 50 kg");
        if (defaultRestSeconds is < 0 or > 900) throw new DomainException("Rest must be 0-900 seconds");
        var overrides = new Dictionary<string, int>();
        foreach (var (k, v) in restOverrides ?? new Dictionary<string, int>())
        {
            if (!Guid.TryParse(k, out _) || v is < 0 or > 900) throw new DomainException("Invalid rest override");
            overrides[k] = v;
        }
        if (overrides.Count > 200) throw new DomainException("Too many rest overrides");
        if (timeZoneId is { Length: > 64 }) throw new DomainException("Invalid time zone");

        WeightUnit = weightUnit;
        DistanceUnit = distanceUnit;
        BarWeightKg = barWeightKg;
        AvailablePlatesKg = plates;
        DefaultRestSeconds = defaultRestSeconds;
        RestOverrides = overrides;
        RestSound = restSound;
        RestVibration = restVibration;
        TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId.Trim();
        UpdatedAt = now;
    }

    public void SetUi(UiPreferences ui, DateTimeOffset now)
    {
        ui.Validate();
        Ui = ui;
        UpdatedAt = now;
    }

    public void SetNotifications(Notifications.NotificationPreferences prefs, DateTimeOffset now)
    {
        prefs.Validate();
        Notifications = prefs;
        UpdatedAt = now;
    }

    public void CompleteOnboarding(DateTimeOffset now)
    {
        OnboardingCompletedAt ??= now;
        UpdatedAt = now;
    }

    public void AcceptHealthNotice(DateTimeOffset now)
    {
        HealthNoticeAcceptedAt = now;
        UpdatedAt = now;
    }

    public void ResetOnboarding(DateTimeOffset now)
    {
        OnboardingCompletedAt = null;
        HealthNoticeAcceptedAt = null;
        UpdatedAt = now;
    }
}
