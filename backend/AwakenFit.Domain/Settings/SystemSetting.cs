namespace AwakenFit.Domain.Settings;

/// <summary>
/// Admin-editable configuration stored as JSON by key (e.g. "workout-rules"), so balance values
/// change without a deploy. Typed records (like WorkoutRules) validate before saving.
/// </summary>
public class SystemSetting
{
    public string Key { get; private set; } = string.Empty;
    public string Json { get; private set; } = "{}";
    public DateTimeOffset UpdatedAt { get; private set; }
    public string? UpdatedBy { get; private set; }

    private SystemSetting() { }

    public static SystemSetting Create(string key, string json, DateTimeOffset now, string? by) =>
        new() { Key = key, Json = json, UpdatedAt = now, UpdatedBy = by };

    public void Set(string json, DateTimeOffset now, string? by)
    {
        Json = json;
        UpdatedAt = now;
        UpdatedBy = by;
    }
}
