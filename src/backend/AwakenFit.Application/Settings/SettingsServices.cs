using System.Text.Json;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Settings;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AwakenFit.Application.Settings;

public interface ISystemSettingsService
{
    Task<WorkoutRules> GetWorkoutRulesAsync(CancellationToken ct = default);
    Task<WorkoutRules> UpdateWorkoutRulesAsync(WorkoutRules rules, CancellationToken ct = default);
    Task<GameBalance> GetGameBalanceAsync(CancellationToken ct = default);
    Task<GameBalance> UpdateGameBalanceAsync(GameBalance balance, CancellationToken ct = default);
    Task<MotivationBalance> GetMotivationBalanceAsync(CancellationToken ct = default);
    Task<MotivationBalance> UpdateMotivationBalanceAsync(MotivationBalance balance, CancellationToken ct = default);
    Task<UiDefaults> GetUiDefaultsAsync(CancellationToken ct = default);
    Task<UiDefaults> UpdateUiDefaultsAsync(UiDefaults defaults, CancellationToken ct = default);
    Task<AwakenFit.Domain.Character.CharacterVisualSettings> GetCharacterVisualsAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Character.CharacterVisualSettings> UpdateCharacterVisualsAsync(AwakenFit.Domain.Character.CharacterVisualSettings settings, CancellationToken ct = default);
    Task<AwakenFit.Domain.Economy.EconomyBalance> GetEconomyAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Economy.EconomyBalance> UpdateEconomyAsync(AwakenFit.Domain.Economy.EconomyBalance balance, CancellationToken ct = default);
    Task<AwakenFit.Domain.Combat.CombatBalance> GetCombatAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Combat.CombatBalance> UpdateCombatAsync(AwakenFit.Domain.Combat.CombatBalance balance, CancellationToken ct = default);
    Task<AwakenFit.Domain.Social.SocialSettings> GetSocialAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Social.SocialSettings> UpdateSocialAsync(AwakenFit.Domain.Social.SocialSettings value, CancellationToken ct = default);
    Task<AwakenFit.Domain.Social.ProfanitySettings> GetProfanityAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Social.ProfanitySettings> UpdateProfanityAsync(AwakenFit.Domain.Social.ProfanitySettings value, CancellationToken ct = default);
    Task<AwakenFit.Domain.Notifications.NotificationSettings> GetNotificationsAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Notifications.NotificationSettings> UpdateNotificationsAsync(AwakenFit.Domain.Notifications.NotificationSettings value,
        CancellationToken ct = default);
    Task<AwakenFit.Domain.Competition.CompetitionSettings> GetCompetitionAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Competition.CompetitionSettings> UpdateCompetitionAsync(AwakenFit.Domain.Competition.CompetitionSettings value,
        CancellationToken ct = default);
    Task<AwakenFit.Domain.Workouts.AdvancedTrainingSettings> GetAdvancedTrainingAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Workouts.AdvancedTrainingSettings> UpdateAdvancedTrainingAsync(AwakenFit.Domain.Workouts.AdvancedTrainingSettings value,
        CancellationToken ct = default);
    Task<AwakenFit.Domain.Seasons.SeasonSettings> GetSeasonsAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Seasons.SeasonSettings> UpdateSeasonsAsync(AwakenFit.Domain.Seasons.SeasonSettings value, CancellationToken ct = default);
    Task<AwakenFit.Domain.Operations.AdminOpsSettings> GetAdminOpsAsync(CancellationToken ct = default);
    Task<AwakenFit.Domain.Operations.AdminOpsSettings> UpdateAdminOpsAsync(AwakenFit.Domain.Operations.AdminOpsSettings value, CancellationToken ct = default);
    /// <summary>Raw access for values the server generates itself (Web Push VAPID keys).</summary>
    Task<T?> GetInternalAsync<T>(string key, CancellationToken ct = default) where T : class;
    Task SetInternalAsync<T>(string key, T value, CancellationToken ct = default) where T : class;
}

/// <summary>Typed access to admin-editable balance settings, cached briefly.</summary>
public sealed class SystemSettingsService(IAppDbContext db, IAuditService audit, IClock clock, ICurrentUser user, IMemoryCache cache)
    : ISystemSettingsService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<WorkoutRules> GetWorkoutRulesAsync(CancellationToken ct = default) => GetAsync<WorkoutRules>(WorkoutRules.SettingKey, ct);

    public async Task<WorkoutRules> UpdateWorkoutRulesAsync(WorkoutRules rules, CancellationToken ct = default)
    {
        rules.Validate();
        await SetAsync(WorkoutRules.SettingKey, rules, ct);
        return rules;
    }

    public Task<GameBalance> GetGameBalanceAsync(CancellationToken ct = default) => GetAsync<GameBalance>(GameBalance.SettingKey, ct);

    public async Task<GameBalance> UpdateGameBalanceAsync(GameBalance balance, CancellationToken ct = default)
    {
        balance.Validate();
        await SetAsync(GameBalance.SettingKey, balance, ct);
        return balance;
    }

    public Task<MotivationBalance> GetMotivationBalanceAsync(CancellationToken ct = default) =>
        GetAsync<MotivationBalance>(MotivationBalance.SettingKey, ct);

    public async Task<MotivationBalance> UpdateMotivationBalanceAsync(MotivationBalance balance, CancellationToken ct = default)
    {
        balance.Validate();
        await SetAsync(MotivationBalance.SettingKey, balance, ct);
        return balance;
    }

    public Task<UiDefaults> GetUiDefaultsAsync(CancellationToken ct = default) => GetAsync<UiDefaults>(UiDefaults.SettingKey, ct);

    public async Task<UiDefaults> UpdateUiDefaultsAsync(UiDefaults defaults, CancellationToken ct = default)
    {
        defaults.Validate();
        await SetAsync(UiDefaults.SettingKey, defaults, ct);
        return defaults;
    }

    public Task<AwakenFit.Domain.Character.CharacterVisualSettings> GetCharacterVisualsAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Character.CharacterVisualSettings>(AwakenFit.Domain.Character.CharacterVisualSettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Character.CharacterVisualSettings> UpdateCharacterVisualsAsync(
        AwakenFit.Domain.Character.CharacterVisualSettings visuals, CancellationToken ct = default)
    {
        visuals.Validate();
        await SetAsync(AwakenFit.Domain.Character.CharacterVisualSettings.SettingKey, visuals, ct);
        return visuals;
    }

    public Task<AwakenFit.Domain.Economy.EconomyBalance> GetEconomyAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Economy.EconomyBalance>(AwakenFit.Domain.Economy.EconomyBalance.SettingKey, ct);

    public async Task<AwakenFit.Domain.Economy.EconomyBalance> UpdateEconomyAsync(AwakenFit.Domain.Economy.EconomyBalance balance,
        CancellationToken ct = default)
    {
        balance.Validate();
        await SetAsync(AwakenFit.Domain.Economy.EconomyBalance.SettingKey, balance, ct);
        return balance;
    }

    public Task<AwakenFit.Domain.Combat.CombatBalance> GetCombatAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Combat.CombatBalance>(AwakenFit.Domain.Combat.CombatBalance.SettingKey, ct);

    public async Task<AwakenFit.Domain.Combat.CombatBalance> UpdateCombatAsync(AwakenFit.Domain.Combat.CombatBalance balance,
        CancellationToken ct = default)
    {
        balance.Validate();
        await SetAsync(AwakenFit.Domain.Combat.CombatBalance.SettingKey, balance, ct);
        return balance;
    }

    public Task<AwakenFit.Domain.Social.SocialSettings> GetSocialAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Social.SocialSettings>(AwakenFit.Domain.Social.SocialSettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Social.SocialSettings> UpdateSocialAsync(AwakenFit.Domain.Social.SocialSettings value, CancellationToken ct = default)
    {
        value.Validate();
        await SetAsync(AwakenFit.Domain.Social.SocialSettings.SettingKey, value, ct);
        return value;
    }

    public Task<AwakenFit.Domain.Social.ProfanitySettings> GetProfanityAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Social.ProfanitySettings>(AwakenFit.Domain.Social.ProfanitySettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Social.ProfanitySettings> UpdateProfanityAsync(AwakenFit.Domain.Social.ProfanitySettings value,
        CancellationToken ct = default)
    {
        value.Validate();
        await SetAsync(AwakenFit.Domain.Social.ProfanitySettings.SettingKey, value, ct);
        return value;
    }

    public Task<AwakenFit.Domain.Notifications.NotificationSettings> GetNotificationsAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Notifications.NotificationSettings>(AwakenFit.Domain.Notifications.NotificationSettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Notifications.NotificationSettings> UpdateNotificationsAsync(
        AwakenFit.Domain.Notifications.NotificationSettings value, CancellationToken ct = default)
    {
        value.Validate();
        await SetAsync(AwakenFit.Domain.Notifications.NotificationSettings.SettingKey, value, ct);
        return value;
    }

    public Task<AwakenFit.Domain.Competition.CompetitionSettings> GetCompetitionAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Competition.CompetitionSettings>(AwakenFit.Domain.Competition.CompetitionSettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Competition.CompetitionSettings> UpdateCompetitionAsync(AwakenFit.Domain.Competition.CompetitionSettings value,
        CancellationToken ct = default)
    {
        value.Validate();
        await SetAsync(AwakenFit.Domain.Competition.CompetitionSettings.SettingKey, value, ct);
        return value;
    }

    public Task<AwakenFit.Domain.Workouts.AdvancedTrainingSettings> GetAdvancedTrainingAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Workouts.AdvancedTrainingSettings>(AwakenFit.Domain.Workouts.AdvancedTrainingSettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Workouts.AdvancedTrainingSettings> UpdateAdvancedTrainingAsync(
        AwakenFit.Domain.Workouts.AdvancedTrainingSettings value, CancellationToken ct = default)
    {
        value.Validate();
        await SetAsync(AwakenFit.Domain.Workouts.AdvancedTrainingSettings.SettingKey, value, ct);
        return value;
    }

    public Task<AwakenFit.Domain.Seasons.SeasonSettings> GetSeasonsAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Seasons.SeasonSettings>(AwakenFit.Domain.Seasons.SeasonSettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Seasons.SeasonSettings> UpdateSeasonsAsync(AwakenFit.Domain.Seasons.SeasonSettings value, CancellationToken ct = default)
    {
        value.Validate();
        await SetAsync(AwakenFit.Domain.Seasons.SeasonSettings.SettingKey, value, ct);
        return value;
    }

    public Task<AwakenFit.Domain.Operations.AdminOpsSettings> GetAdminOpsAsync(CancellationToken ct = default) =>
        GetAsync<AwakenFit.Domain.Operations.AdminOpsSettings>(AwakenFit.Domain.Operations.AdminOpsSettings.SettingKey, ct);

    public async Task<AwakenFit.Domain.Operations.AdminOpsSettings> UpdateAdminOpsAsync(AwakenFit.Domain.Operations.AdminOpsSettings value,
        CancellationToken ct = default)
    {
        value.Validate();
        await SetAsync(AwakenFit.Domain.Operations.AdminOpsSettings.SettingKey, value, ct);
        return value;
    }

    public async Task<T?> GetInternalAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        var row = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, ct);
        return row is null ? null : JsonSerializer.Deserialize<T>(row.Json, Json);
    }

    public async Task SetInternalAsync<T>(string key, T value, CancellationToken ct = default) where T : class
    {
        var json = JsonSerializer.Serialize(value, Json);
        var row = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null) db.SystemSettings.Add(SystemSetting.Create(key, json, clock.UtcNow, "system"));
        else row.Set(json, clock.UtcNow, "system");
        await db.SaveChangesAsync(ct);
    }

    private async Task<T> GetAsync<T>(string key, CancellationToken ct) where T : class, new()
    {
        var cacheKey = "settings:" + key;
        if (cache.TryGetValue(cacheKey, out T? cached) && cached is not null) return cached;
        var row = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, ct);
        var value = row is null ? new T() : JsonSerializer.Deserialize<T>(row.Json, Json) ?? new T();
        cache.Set(cacheKey, value, TimeSpan.FromSeconds(30));
        return value;
    }

    private async Task SetAsync<T>(string key, T value, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(value, Json);
        var row = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        var before = row?.Json;
        if (row is null) db.SystemSettings.Add(SystemSetting.Create(key, json, clock.UtcNow, user.UserName));
        else row.Set(json, clock.UtcNow, user.UserName);
        audit.Record(AuditActions.SettingsUpdated, nameof(SystemSetting), key, before, json);
        await db.SaveChangesAsync(ct);
        cache.Remove("settings:" + key);
    }
}

public sealed record UserSettingsDto(WeightUnit WeightUnit, DistanceUnit DistanceUnit, double BarWeightKg,
    IReadOnlyList<double> AvailablePlatesKg, int DefaultRestSeconds, IReadOnlyDictionary<string, int> RestOverrides,
    bool RestSound, bool RestVibration, string? TimeZoneId)
{
    public static UserSettingsDto From(UserSettings s) => new(s.WeightUnit, s.DistanceUnit, s.BarWeightKg, s.AvailablePlatesKg,
        s.DefaultRestSeconds, s.RestOverrides, s.RestSound, s.RestVibration, s.TimeZoneId);
}

public interface IUserSettingsService
{
    Task<UserSettingsDto> GetAsync(CancellationToken ct = default);
    Task<UserSettingsDto> UpdateAsync(UserSettingsDto request, CancellationToken ct = default);
}

/// <summary>Units (I10), plates (I3) and rest timer preferences (I1) for the signed-in user.</summary>
public sealed class UserSettingsService(IAppDbContext db, ICurrentUser user, IClock clock) : IUserSettingsService
{
    public async Task<UserSettingsDto> GetAsync(CancellationToken ct = default)
    {
        var id = user.RequireUserId();
        var s = await db.UserSettings.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == id, ct);
        return UserSettingsDto.From(s ?? UserSettings.CreateDefault(id, clock.UtcNow));
    }

    public async Task<UserSettingsDto> UpdateAsync(UserSettingsDto r, CancellationToken ct = default)
    {
        var id = user.RequireUserId();
        var s = await db.UserSettings.FirstOrDefaultAsync(x => x.UserId == id, ct);
        if (s is null)
        {
            s = UserSettings.CreateDefault(id, clock.UtcNow);
            db.UserSettings.Add(s);
        }
        s.Update(r.WeightUnit, r.DistanceUnit, r.BarWeightKg, r.AvailablePlatesKg ?? UserSettings.DefaultPlatesKg, r.DefaultRestSeconds,
            r.RestOverrides, r.RestSound, r.RestVibration, r.TimeZoneId, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return UserSettingsDto.From(s);
    }
}
