using System.Net;
using System.Net.Http.Json;

namespace AwakenFit.Tests.Api;

/// <summary>Own factory instance: toggling maintenance must not leak into other test classes.</summary>
public class MaintenanceTests : IClassFixture<AwakenFactory>
{
    private readonly AwakenFactory _factory;
    public MaintenanceTests(AwakenFactory factory) => _factory = factory;

    [Fact]
    public async Task Maintenance_blocks_users_but_not_admins_or_public_endpoints()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (user, _) = await _factory.RegisterAsync("maintuser");

        (await admin.PutAsJsonAsync("/api/admin/maintenance", new { enabled = true, message = "Güncelleme", estimatedEndAt = DateTimeOffset.UtcNow.AddMinutes(30) }))
            .EnsureSuccessStatusCode();
        try
        {
            var blocked = await user.GetAsync("/api/sessions");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, blocked.StatusCode);
            Assert.Contains("MAINTENANCE", await blocked.Content.ReadAsStringAsync());
            Assert.True(blocked.Headers.RetryAfter is not null);

            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/sessions")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/version")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/system/status")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/auth/me")).StatusCode);
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/admin/maintenance", new { enabled = false })).EnsureSuccessStatusCode();
        }

        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/sessions")).StatusCode);
    }
}
