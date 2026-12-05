using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Settings;

/// <summary>Appearance, sound and onboarding state of the signed-in user.</summary>
public sealed record UiStateDto(UiPreferences Preferences, bool Customized, DateTimeOffset? OnboardingCompletedAt,
    DateTimeOffset? HealthNoticeAcceptedAt, bool OnboardingEnabled, LocalizedText HealthNotice);

/// <summary>What the login screen needs before anyone signs in.</summary>
public sealed record PublicUiDto(UiPreferences Preferences, LocalizedText HealthNotice);

public interface IUiService
{
    Task<UiStateDto> GetAsync(CancellationToken ct = default);
    Task<UiStateDto> SavePreferencesAsync(UiPreferences preferences, CancellationToken ct = default);
    Task<UiStateDto> CompleteOnboardingAsync(CancellationToken ct = default);
    Task<UiStateDto> AcceptHealthNoticeAsync(CancellationToken ct = default);
    Task<PublicUiDto> GetPublicAsync(CancellationToken ct = default);
    Task<UiDefaults> GetDefaultsAsync(CancellationToken ct = default);
    Task<UiDefaults> SaveDefaultsAsync(UiDefaults defaults, CancellationToken ct = default);
    Task ResetOnboardingAsync(Guid userId, CancellationToken ct = default);
}

public sealed class UiService(IAppDbContext db, ICurrentUser user, IClock clock, ISystemSettingsService settings, IAuditService audit) : IUiService
{
    public async Task<UiStateDto> GetAsync(CancellationToken ct = default)
    {
        var id = user.RequireUserId();
        var s = await db.UserSettings.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == id, ct);
        return await ToDto(s, ct);
    }

    public Task<UiStateDto> SavePreferencesAsync(UiPreferences preferences, CancellationToken ct = default) =>
        MutateAsync(s => s.SetUi(preferences, clock.UtcNow), ct);

    public Task<UiStateDto> CompleteOnboardingAsync(CancellationToken ct = default) => MutateAsync(s => s.CompleteOnboarding(clock.UtcNow), ct);

    public Task<UiStateDto> AcceptHealthNoticeAsync(CancellationToken ct = default) => MutateAsync(s => s.AcceptHealthNotice(clock.UtcNow), ct);

    public async Task<PublicUiDto> GetPublicAsync(CancellationToken ct = default)
    {
        var d = await settings.GetUiDefaultsAsync(ct);
        return new PublicUiDto(d.Preferences, d.HealthNotice);
    }

    public Task<UiDefaults> GetDefaultsAsync(CancellationToken ct = default) => settings.GetUiDefaultsAsync(ct);

    public Task<UiDefaults> SaveDefaultsAsync(UiDefaults defaults, CancellationToken ct = default) => settings.UpdateUiDefaultsAsync(defaults, ct);

    /// <summary>Admin: show the onboarding and health notice again (support, testing). Audited.</summary>
    public async Task ResetOnboardingAsync(Guid userId, CancellationToken ct = default)
    {
        var s = await db.UserSettings.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (s is null) return;
        s.ResetOnboarding(clock.UtcNow);
        audit.Record(AuditActions.OnboardingReset, "User", userId.ToString(), null, null);
        await db.SaveChangesAsync(ct);
    }

    private async Task<UiStateDto> MutateAsync(Action<UserSettings> change, CancellationToken ct)
    {
        var id = user.RequireUserId();
        var s = await db.UserSettings.FirstOrDefaultAsync(x => x.UserId == id, ct);
        if (s is null)
        {
            s = UserSettings.CreateDefault(id, clock.UtcNow);
            db.UserSettings.Add(s);
        }
        change(s);
        await db.SaveChangesAsync(ct);
        return await ToDto(s, ct);
    }

    private async Task<UiStateDto> ToDto(UserSettings? s, CancellationToken ct)
    {
        var d = await settings.GetUiDefaultsAsync(ct);
        return new UiStateDto(s?.Ui ?? d.Preferences, s?.Ui is not null, s?.OnboardingCompletedAt, s?.HealthNoticeAcceptedAt,
            d.OnboardingEnabled, d.HealthNotice);
    }
}
