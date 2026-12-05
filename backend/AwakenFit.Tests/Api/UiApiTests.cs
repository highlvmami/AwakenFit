using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace AwakenFit.Tests.Api;

public sealed class UiApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public UiApiTests(AwakenFactory factory) => _factory = factory;

    private sealed record Prefs(string Theme, string TextSize, string Palette, string Motion, bool SoundOn, double EffectsVolume, bool MusicOn, double MusicVolume);
    private sealed record Text(string Tr, string? En);
    private sealed record UiState(Prefs Preferences, bool Customized, DateTimeOffset? OnboardingCompletedAt, DateTimeOffset? HealthNoticeAcceptedAt,
        bool OnboardingEnabled, Text HealthNotice);
    private sealed record Defaults(Prefs Preferences, bool OnboardingEnabled, Text HealthNotice);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    [Fact]
    public async Task Preferences_onboarding_and_health_notice_round_trip()
    {
        var (c, auth) = await _factory.RegisterAsync("ui_hunter");

        var start = await Read<UiState>(await c.GetAsync("/api/me/ui"));
        Assert.False(start.Customized);
        Assert.Equal("system", start.Preferences.Theme);
        Assert.Null(start.OnboardingCompletedAt);
        Assert.Null(start.HealthNoticeAcceptedAt);

        var saved = await Read<UiState>(await c.PutAsJsonAsync("/api/me/ui/preferences", start.Preferences with { Theme = "crimson", TextSize = "large", MusicOn = true }));
        Assert.True(saved.Customized);
        Assert.Equal("crimson", saved.Preferences.Theme);
        Assert.Equal("large", (await Read<UiState>(await c.GetAsync("/api/me/ui"))).Preferences.TextSize);

        var bad = await c.PutAsJsonAsync("/api/me/ui/preferences", start.Preferences with { Theme = "neon" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("UI_INVALID", (await bad.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code);

        Assert.NotNull((await Read<UiState>(await c.PostAsync("/api/me/ui/health-notice", null))).HealthNoticeAcceptedAt);
        Assert.NotNull((await Read<UiState>(await c.PostAsync("/api/me/ui/onboarding", null))).OnboardingCompletedAt);

        // Admin can show the onboarding again.
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{auth.User.Id}/reset-onboarding", null)).StatusCode);
        var reset = await Read<UiState>(await c.GetAsync("/api/me/ui"));
        Assert.Null(reset.OnboardingCompletedAt);
        Assert.Null(reset.HealthNoticeAcceptedAt);
        Assert.Equal("crimson", reset.Preferences.Theme);
    }

    [Fact]
    public async Task Admin_defaults_apply_to_new_users_and_public_endpoint()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (user, _) = await _factory.RegisterAsync("ui_plain");
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/settings/ui-defaults")).StatusCode);

        var current = await Read<Defaults>(await admin.GetAsync("/api/admin/settings/ui-defaults"));
        try
        {
            var changed = current with { Preferences = current.Preferences with { Theme = "shadow" }, HealthNotice = new("Dikkatli ol.", "Be careful.") };
            Assert.Equal("shadow", (await Read<Defaults>(await admin.PutAsJsonAsync("/api/admin/settings/ui-defaults", changed))).Preferences.Theme);

            var state = await Read<UiState>(await user.GetAsync("/api/me/ui"));
            Assert.Equal("shadow", state.Preferences.Theme);
            Assert.Equal("Dikkatli ol.", state.HealthNotice.Tr);

            var anon = _factory.CreateClient();
            var pub = await Read<JsonElement>(await anon.GetAsync("/api/ui/defaults"));
            Assert.Contains("shadow", pub.GetRawText());

            var invalid = await admin.PutAsJsonAsync("/api/admin/settings/ui-defaults", changed with { HealthNotice = new("", null) });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        finally
        {
            await admin.PutAsJsonAsync("/api/admin/settings/ui-defaults", current);
        }
    }
}
