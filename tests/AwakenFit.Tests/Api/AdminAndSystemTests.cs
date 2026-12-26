using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwakenFit.Domain.Auditing;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Tests.Api;

public class AdminAndSystemTests : IClassFixture<AwakenFactory>
{
    private readonly AwakenFactory _factory;
    public AdminAndSystemTests(AwakenFactory factory) => _factory = factory;

    private sealed record VersionBody(string WebVersion, string MinNativeVersion, string LatestNativeVersion, string? ApkUrl, string? ApkSha256, string Changelog);
    private sealed record Paged<T>(List<T> Items, int TotalCount);
    private sealed record AuditBody(string Action, string ActorName, string? OldValue, string? NewValue);

    [Fact]
    public async Task Health_endpoint_is_public_and_healthy()
    {
        var res = await _factory.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("Healthy", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Version_endpoint_is_public()
    {
        var v = await _factory.CreateClient().GetFromJsonAsync<VersionBody>("/api/version");
        Assert.True(AwakenFit.Domain.Versioning.SemanticVersion.TryParse(v!.WebVersion, out _));
    }

    [Fact]
    public async Task Admin_endpoints_reject_normal_users_and_anonymous()
    {
        var (user, _) = await _factory.RegisterAsync("plainuser");
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/admin/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Version_update_is_served_and_audited()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var res = await admin.PutAsJsonAsync("/api/admin/version", new
        {
            webVersion = "0.2.0", minNativeVersion = "0.1.0", latestNativeVersion = "0.3.0",
            apkUrl = "https://example.com/a.apk", apkSha256 = new string('b', 64), changelog = "- yeni",
        });
        res.EnsureSuccessStatusCode();

        var v = await _factory.CreateClient().GetFromJsonAsync<VersionBody>("/api/version");
        Assert.Equal("0.2.0", v!.WebVersion);
        Assert.Equal("0.3.0", v.LatestNativeVersion);

        var audit = await admin.GetFromJsonAsync<Paged<AuditBody>>($"/api/admin/audit-logs?action={AuditActions.VersionUpdated}");
        var entry = Assert.Single(audit!.Items);
        Assert.Equal("admin", entry.ActorName);
        Assert.Contains("0.1.0", entry.OldValue);
        Assert.Contains("0.2.0", entry.NewValue);
    }

    [Fact]
    public async Task Invalid_version_is_rejected()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var res = await admin.PutAsJsonAsync("/api/admin/version", new
        {
            webVersion = "x", minNativeVersion = "0.1.0", latestNativeVersion = "0.1.0",
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Role_change_is_audited_and_admin_cannot_demote_self()
    {
        var (admin, adminAuth) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (_, target) = await _factory.RegisterAsync("futuremod");

        (await admin.PutAsJsonAsync($"/api/admin/users/{target.User.Id}/roles", new { roles = new[] { "Moderator" } })).EnsureSuccessStatusCode();
        var (mod, _) = await _factory.SignInAsync("futuremod", "Hunter123");
        Assert.Equal(HttpStatusCode.OK, (await mod.GetAsync("/api/admin/users")).StatusCode);       // staff
        Assert.Equal(HttpStatusCode.Forbidden, (await mod.GetAsync("/api/admin/audit-logs")).StatusCode); // admin only

        var self = await admin.PutAsJsonAsync($"/api/admin/users/{adminAuth.User.Id}/roles", new { roles = new[] { "User" } });
        Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);
    }

    [Fact]
    public void Audit_log_entries_cannot_be_modified()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = AuditLog.Create(null, "test", "x", "y", null, null, null, null, DateTimeOffset.UtcNow);
        db.AuditLogs.Add(entry);
        db.SaveChanges();

        db.AuditLogs.Remove(entry);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task Feature_flags_can_be_created_and_evaluated()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        (await admin.PostAsJsonAsync("/api/admin/feature-flags", new
        {
            key = "test.admins-only", description = "t", enabled = true, rolloutPercent = 100,
            allowedRoles = new[] { "Admin" }, allowedUserIds = Array.Empty<Guid>(),
        })).EnsureSuccessStatusCode();

        var forAdmin = await admin.GetFromJsonAsync<Dictionary<string, bool>>("/api/features");
        var forAnon = await _factory.CreateClient().GetFromJsonAsync<Dictionary<string, bool>>("/api/features");
        Assert.True(forAdmin!["test.admins-only"]);
        Assert.False(forAnon!["test.admins-only"]);
        Assert.True(forAnon["auth.registration"]);
    }

    [Fact]
    public async Task Client_errors_are_stored_scrubbed()
    {
        (await _factory.CreateClient().PostAsJsonAsync("/api/client-errors", new
        {
            message = "boom Bearer abc.def.ghi for x@y.com", stack = "at f()", url = "/home?token=secret", appVersion = "0.1.0",
        })).EnsureSuccessStatusCode();

        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var json = await admin.GetStringAsync("/api/admin/errors?source=Frontend");
        Assert.Contains("boom", json);
        Assert.DoesNotContain("abc.def.ghi", json);
        Assert.DoesNotContain("x@y.com", json);
        Assert.DoesNotContain("secret", json);
    }

    [Fact]
    public async Task Swagger_document_is_served()
    {
        var doc = await _factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
        using var json = JsonDocument.Parse(doc);
        Assert.True(json.RootElement.GetProperty("paths").TryGetProperty("/api/version", out _));
    }
}
