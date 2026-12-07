using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwakenFit.Application.Admin;
using Microsoft.Extensions.DependencyInjection;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AwakenFit.Tests.Api;

/// <summary>Stage 13 — announcements (P1), bulk grants, sanctions, view-as (P2), support (P4), statistics, backups (O3).</summary>
public sealed class AdminOpsApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public AdminOpsApiTests(AwakenFactory factory) => _factory = factory;

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return string.IsNullOrEmpty(body) ? new JsonObject() : JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        return JsonNode.Parse(body)?["code"]?.GetValue<string>() ?? $"{(int)res.StatusCode}: {body}";
    }

    private Task<(HttpClient Client, AuthBody Auth)> Admin() => _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);

    private static async Task<JsonArray> Notifications(HttpClient c) => (await Read(await c.GetAsync("/api/notifications")))["items"]!.AsArray();

    private async Task<int> RunJobsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAdminJobs>().RunDueAsync();
    }

    private static byte[] Jpeg()
    {
        using var img = new Image<Rgb24>(200, 120);
        for (var y = 0; y < 120; y++)
        for (var x = 0; x < 200; x++)
            img[x, y] = new Rgb24((byte)x, (byte)(y * 2), 60);
        using var ms = new MemoryStream();
        img.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    // ------------------------------------------------------------------------------------------------ P1 announcements

    [Fact]
    public async Task Targeted_announcement_reaches_only_its_audience_and_can_be_dismissed()
    {
        var (admin, _) = await Admin();
        var (picked, pickedAuth) = await _factory.RegisterAsync("ann_picked");
        var (other, _) = await _factory.RegisterAsync("ann_other");

        var body = new
        {
            title = new { tr = "Bakım", en = "Maintenance" }, body = new { tr = "Gece bakım var", en = "Maintenance tonight" },
            link = "/settings", push = true, audience = new { userIds = new[] { pickedAuth.User.Id } },
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await picked.PostAsJsonAsync("/api/admin/announcements", body)).StatusCode);

        var preview = await Read(await admin.PostAsJsonAsync("/api/admin/audience/preview", body.audience));
        Assert.Equal(1, preview["matching"]!.GetValue<int>());
        Assert.Contains(preview["sample"]!.AsArray(), n => n!.GetValue<string>() == "ann_picked");

        var created = await Read(await admin.PostAsJsonAsync("/api/admin/announcements", body));
        var id = created["id"]!.GetValue<Guid>();
        Assert.Equal("Done", created["status"]!.GetValue<string>());
        Assert.Equal(1, created["recipients"]!.GetValue<int>());

        var banners = (await Read(await picked.GetAsync("/api/announcements"))).AsArray();
        var banner = Assert.Single(banners, b => b!["id"]!.GetValue<Guid>() == id)!;
        Assert.Equal("Bakım", banner["title"]!.GetValue<string>()); // Turkish account
        Assert.Equal("/settings", banner["link"]!.GetValue<string>());
        Assert.Contains(await Notifications(picked), n => n!["type"]!.GetValue<string>() == "announcement"
                                                         && n["title"]!.GetValue<string>().Contains("Bakım"));

        Assert.DoesNotContain((await Read(await other.GetAsync("/api/announcements"))).AsArray(), b => b!["id"]!.GetValue<Guid>() == id);
        Assert.DoesNotContain(await Notifications(other), n => n!["type"]!.GetValue<string>() == "announcement");

        // Running again changes nothing (receipts).
        await RunJobsAsync();
        Assert.Single(await Notifications(picked), n => n!["type"]!.GetValue<string>() == "announcement");

        (await picked.PostAsync($"/api/announcements/{id}/dismiss", null)).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Read(await picked.GetAsync("/api/announcements"))).AsArray(), b => b!["id"]!.GetValue<Guid>() == id);
        Assert.Equal(1, (await Read(await admin.GetAsync($"/api/admin/announcements/{id}")))["dismissed"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/announcements/{id}/dismiss", null)).StatusCode);
    }

    [Fact]
    public async Task Scheduled_announcement_waits_can_be_edited_and_cancelled()
    {
        var (admin, _) = await Admin();
        var (user, auth) = await _factory.RegisterAsync("ann_sched");
        var at = DateTimeOffset.UtcNow.AddDays(2);
        var body = new
        {
            title = new { tr = "Etkinlik" }, body = new { tr = "Yarın başlıyor" }, push = false,
            audience = new { userIds = new[] { auth.User.Id } }, scheduledAt = at,
        };
        var created = await Read(await admin.PostAsJsonAsync("/api/admin/announcements", body));
        var id = created["id"]!.GetValue<Guid>();
        Assert.Equal("Scheduled", created["status"]!.GetValue<string>());
        await RunJobsAsync();
        Assert.DoesNotContain((await Read(await user.GetAsync("/api/announcements"))).AsArray(), b => b!["id"]!.GetValue<Guid>() == id);

        var edited = await Read(await admin.PutAsJsonAsync($"/api/admin/announcements/{id}", body with { title = new { tr = "Etkinlik!" } }));
        Assert.Equal("Etkinlik!", edited["title"]!["tr"]!.GetValue<string>());

        var cancelled = await Read(await admin.PostAsync($"/api/admin/announcements/{id}/cancel", null));
        Assert.Equal("Cancelled", cancelled["status"]!.GetValue<string>());
        Assert.Equal("JOB_FINISHED", await Code(await admin.PostAsync($"/api/admin/announcements/{id}/cancel", null)));
        Assert.Equal("JOB_STARTED", await Code(await admin.PutAsJsonAsync($"/api/admin/announcements/{id}", body)));

        Assert.Equal("ANNOUNCEMENT_INVALID", await Code(await admin.PostAsJsonAsync("/api/admin/announcements",
            new { title = new { tr = "X" }, body = new { tr = "Y" }, link = "https://example.com" })));
        Assert.Equal("AUDIENCE_INVALID", await Code(await admin.PostAsJsonAsync("/api/admin/announcements",
            new { title = new { tr = "X" }, body = new { tr = "Y" }, audience = new { language = "de" } })));

        var list = await Read(await admin.GetAsync("/api/admin/announcements"));
        Assert.Contains(list["items"]!.AsArray(), a => a!["id"]!.GetValue<Guid>() == id);
    }

    // ------------------------------------------------------------------------------------------------ bulk grants

    [Fact]
    public async Task Bulk_grant_pays_each_picked_user_once_and_notifies()
    {
        var (admin, _) = await Admin();
        var (a, aAuth) = await _factory.RegisterAsync("bulk_a");
        var (b, bAuth) = await _factory.RegisterAsync("bulk_b");
        var (c, _) = await _factory.RegisterAsync("bulk_c");
        async Task<long> Gold(HttpClient x) => (await Read(await x.GetAsync("/api/me/inventory")))["gold"]!.GetValue<long>();
        var before = (await Gold(a), await Gold(b), await Gold(c));

        var request = new
        {
            gold = 123, diamonds = 4, itemKey = "chest-wooden", quantity = 2, reason = "Sunucu kesintisi telafisi", notify = true,
            message = new { tr = "Kusura bakmayın", en = "Sorry" }, audience = new { userIds = new[] { aAuth.User.Id, bAuth.User.Id } },
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await a.PostAsJsonAsync("/api/admin/bulk-grants", request)).StatusCode);
        var job = await Read(await admin.PostAsJsonAsync("/api/admin/bulk-grants", request));
        Assert.Equal("Done", job["status"]!.GetValue<string>());
        Assert.Equal(2, job["recipients"]!.GetValue<int>());

        await RunJobsAsync(); // nothing left to do
        Assert.Equal(before.Item1 + 123, await Gold(a));
        Assert.Equal(before.Item2 + 123, await Gold(b));
        Assert.Equal(before.Item3, await Gold(c));
        var inv = await Read(await a.GetAsync("/api/me/inventory"));
        Assert.Equal(2, inv["items"]!.AsArray().First(i => i!["itemKey"]!.GetValue<string>() == "chest-wooden")!["quantity"]!.GetValue<int>());
        var note = (await Notifications(a)).First(n => n!["title"]!.GetValue<string>().Contains("HEDİYE"))!;
        Assert.Contains("123", note["body"]!.GetValue<string>());
        Assert.Contains("Kusura bakmayın", note["body"]!.GetValue<string>());
        Assert.DoesNotContain(await Notifications(c), n => n!["title"]!.GetValue<string>().Contains("HEDİYE"));

        Assert.Equal("ITEM_UNKNOWN", await Code(await admin.PostAsJsonAsync("/api/admin/bulk-grants",
            new { gold = 0, diamonds = 0, itemKey = "no-such-item", quantity = 1, reason = "x" })));
        Assert.Equal("BULK_INVALID", await Code(await admin.PostAsJsonAsync("/api/admin/bulk-grants",
            new { gold = -10, diamonds = 0, quantity = 0, reason = "x" })));
        Assert.Equal("BULK_INVALID", await Code(await admin.PostAsJsonAsync("/api/admin/bulk-grants",
            new { gold = 10, diamonds = 0, quantity = 0, reason = "" })));

        var audit = await Read(await admin.GetAsync("/api/admin/audit-logs?action=bulk-grants.created"));
        Assert.True(audit["totalCount"]!.GetValue<int>() >= 1);
    }

    [Fact]
    public async Task Scheduled_bulk_grant_can_be_cancelled_before_paying()
    {
        var (admin, _) = await Admin();
        var (u, auth) = await _factory.RegisterAsync("bulk_sched");
        var gold = (await Read(await u.GetAsync("/api/me/inventory")))["gold"]!.GetValue<long>();
        var job = await Read(await admin.PostAsJsonAsync("/api/admin/bulk-grants", new
        {
            gold = 50, diamonds = 0, quantity = 0, reason = "Hafta sonu hediyesi", notify = false,
            audience = new { userIds = new[] { auth.User.Id } }, scheduledAt = DateTimeOffset.UtcNow.AddHours(5),
        }));
        Assert.Equal("Scheduled", job["status"]!.GetValue<string>());
        var id = job["id"]!.GetValue<Guid>();
        Assert.Equal("Cancelled", (await Read(await admin.PostAsync($"/api/admin/bulk-grants/{id}/cancel", null)))["status"]!.GetValue<string>());
        await RunJobsAsync();
        Assert.Equal(gold, (await Read(await u.GetAsync("/api/me/inventory")))["gold"]!.GetValue<long>());
    }

    // ------------------------------------------------------------------------------------------------ sanctions

    [Fact]
    public async Task Suspension_signs_out_blocks_sign_in_with_details_and_can_be_lifted()
    {
        var (admin, adminAuth) = await Admin();
        var (user, auth) = await _factory.RegisterAsync("sanction_user");
        var id = auth.User.Id;

        var s = await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/sanctions", new { kind = "Suspend", reason = "Spam mesajlar", days = 3 }));
        Assert.True(s["active"]!.GetValue<bool>());
        Assert.Equal("Suspend", s["kind"]!.GetValue<string>());

        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync("/api/me/progress")).StatusCode); // signed out everywhere
        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { login = "sanction_user", password = "Hunter123" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        var error = JsonNode.Parse(await login.Content.ReadAsStringAsync())!;
        Assert.Equal("ACCOUNT_SUSPENDED", error["code"]!.GetValue<string>());
        Assert.Equal("Spam mesajlar", error["details"]!["reason"]!.GetValue<string>());

        var listed = await Read(await admin.GetAsync($"/api/admin/users/{id}"));
        Assert.Equal("Suspend", listed["sanction"]!.GetValue<string>());

        // A ban replaces the suspension.
        var ban = await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/sanctions", new { kind = "Ban", reason = "Hile" }));
        Assert.Equal("Ban", ban["kind"]!.GetValue<string>());
        var history = (await Read(await admin.GetAsync($"/api/admin/users/{id}/sanctions"))).AsArray();
        Assert.Equal(2, history.Count);
        Assert.Single(history, h => h!["active"]!.GetValue<bool>());
        var banned = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { login = "sanction_user", password = "Hunter123" });
        Assert.Equal("ACCOUNT_BANNED", await Code(banned));

        var stats = await Read(await admin.GetAsync("/api/admin/stats"));
        Assert.True(stats["banned"]!.GetValue<int>() >= 1);

        (await admin.DeleteAsync($"/api/admin/users/{id}/sanctions")).EnsureSuccessStatusCode();
        await _factory.SignInAsync("sanction_user", "Hunter123");
        Assert.Equal("NO_ACTIVE_SANCTION", await Code(await admin.DeleteAsync($"/api/admin/users/{id}/sanctions")));

        Assert.Equal("CANNOT_SANCTION_SELF", await Code(await admin.PostAsJsonAsync($"/api/admin/users/{adminAuth.User.Id}/sanctions",
            new { kind = "Suspend", reason = "x", days = 1 })));
        Assert.Equal("SANCTION_INVALID", await Code(await admin.PostAsJsonAsync($"/api/admin/users/{id}/sanctions",
            new { kind = "Suspend", reason = "", days = 1 })));
    }

    [Fact]
    public async Task Moderators_can_only_suspend_briefly()
    {
        var (admin, adminAuth) = await Admin();
        var (_, modAuth) = await _factory.RegisterAsync("ops_mod");
        (await admin.PutAsJsonAsync($"/api/admin/users/{modAuth.User.Id}/roles", new { roles = new[] { "Moderator" } })).EnsureSuccessStatusCode();
        var (mod, _) = await _factory.SignInAsync("ops_mod", "Hunter123");
        var (_, target) = await _factory.RegisterAsync("ops_target");

        Assert.Equal("SANCTION_ADMIN_ONLY", await Code(await mod.PostAsJsonAsync($"/api/admin/users/{target.User.Id}/sanctions",
            new { kind = "Ban", reason = "x" })));
        Assert.Equal("SANCTION_ADMIN_ONLY", await Code(await mod.PostAsJsonAsync($"/api/admin/users/{target.User.Id}/sanctions",
            new { kind = "Suspend", reason = "x", days = 30 })));
        (await mod.PostAsJsonAsync($"/api/admin/users/{target.User.Id}/sanctions", new { kind = "Suspend", reason = "Küfür", days = 2 }))
            .EnsureSuccessStatusCode();
        Assert.Equal("CANNOT_SANCTION_STAFF", await Code(await mod.PostAsJsonAsync($"/api/admin/users/{adminAuth.User.Id}/sanctions",
            new { kind = "Suspend", reason = "x", days = 1 })));
        Assert.Equal(HttpStatusCode.Forbidden, (await mod.PostAsJsonAsync($"/api/admin/users/{target.User.Id}/view-as", new { reason = "x" })).StatusCode);
    }

    // ------------------------------------------------------------------------------------------------ P2 view as user

    [Fact]
    public async Task View_as_is_read_only_audited_and_keeps_private_areas_closed()
    {
        var (admin, _) = await Admin();
        var (_, auth) = await _factory.RegisterAsync("viewed_user");
        Assert.Equal("VIEW_AS_REASON", await Code(await admin.PostAsJsonAsync($"/api/admin/users/{auth.User.Id}/view-as", new { reason = "" })));

        var view = await Read(await admin.PostAsJsonAsync($"/api/admin/users/{auth.User.Id}/view-as", new { reason = "Görev sayacı hatası #42" }));
        Assert.True(view["readOnly"]!.GetValue<bool>());
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", view["accessToken"]!.GetValue<string>());

        var progress = await client.GetAsync("/api/me/progress");
        Assert.Equal(HttpStatusCode.OK, progress.StatusCode);
        Assert.True(progress.Headers.Contains("X-View-As"));
        var status = await Read(await client.GetAsync("/api/view-as"));
        Assert.True(status["active"]!.GetValue<bool>());
        Assert.Equal(auth.User.Id, status["userId"]!.GetValue<Guid>());
        Assert.Equal("admin", status["viewerName"]!.GetValue<string>());

        Assert.Equal("VIEW_AS_READ_ONLY", await Code(await client.PostAsJsonAsync("/api/support/tickets/00000000-0000-0000-0000-000000000000/reply",
            new { body = "x" })));
        Assert.Equal("VIEW_AS_PRIVATE", await Code(await client.GetAsync("/api/body/photos")));
        Assert.Equal("VIEW_AS_PRIVATE", await Code(await client.GetAsync("/api/chat/conversations")));
        Assert.Equal("VIEW_AS_PRIVATE", await Code(await client.GetAsync("/api/admin/dashboard")));

        var plain = await Read(await (await _factory.RegisterAsync("not_viewing")).Client.GetAsync("/api/view-as"));
        Assert.False(plain["active"]!.GetValue<bool>());

        var audit = await Read(await admin.GetAsync("/api/admin/audit-logs?action=user.viewed-as"));
        Assert.True(audit["totalCount"]!.GetValue<int>() >= 1);
    }

    // ------------------------------------------------------------------------------------------------ P4 support

    [Fact]
    public async Task Support_ticket_with_screenshot_reply_and_status_flow()
    {
        var (admin, _) = await Admin();
        var (user, _) = await _factory.RegisterAsync("support_user");
        var (stranger, _) = await _factory.RegisterAsync("support_stranger");

        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Jpeg());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "shot.jpg");
        form.Add(new StringContent("Bug"), "kind");
        form.Add(new StringContent("Görev ilerlemiyor"), "subject");
        form.Add(new StringContent("Şınav görevi 50'de takıldı"), "body");
        form.Add(new StringContent("/quests"), "page");
        form.Add(new StringContent("1.4.0"), "appVersion");
        form.Add(new StringContent("web"), "platform");
        var ticket = await Read(await user.PostAsync("/api/support/tickets", form));
        var id = ticket["id"]!.GetValue<Guid>();
        Assert.True(ticket["hasScreenshot"]!.GetValue<bool>());
        Assert.Equal("Open", ticket["status"]!.GetValue<string>());

        var shot = await user.GetAsync($"/api/support/tickets/{id}/screenshot");
        Assert.Equal("image/jpeg", shot.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/support/tickets/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/support")).StatusCode);

        var inbox = await Read(await admin.GetAsync("/api/admin/support?status=Open"));
        var row = inbox["items"]!.AsArray().First(t => t!["id"]!.GetValue<Guid>() == id)!;
        Assert.True(row["unread"]!.GetValue<bool>());
        Assert.Equal("support_user", row["userName"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/admin/support/{id}/screenshot")).StatusCode);

        var replied = await Read(await admin.PostAsJsonAsync($"/api/admin/support/{id}/reply", new { body = "Düzelttik, tekrar dener misin?" }));
        Assert.Equal("InReview", replied["status"]!.GetValue<string>());
        Assert.Contains(await Notifications(user), n => n!["type"]!.GetValue<string>() == "support");
        Assert.True((await Read(await user.GetAsync("/api/support/tickets"))).AsArray().First(t => t!["id"]!.GetValue<Guid>() == id)!["unread"]!
            .GetValue<bool>());

        var solved = await Read(await admin.PutAsJsonAsync($"/api/admin/support/{id}/status", new { status = "Solved" }));
        Assert.Equal("Solved", solved["status"]!.GetValue<string>());
        Assert.Contains(await Notifications(user), n => n!["body"]!.GetValue<string>().Contains("Çözüldü"));

        var thread = await Read(await user.GetAsync($"/api/support/tickets/{id}"));
        Assert.Equal(2, thread["messages"]!.AsArray().Count);
        Assert.True(thread["messages"]![1]!["fromStaff"]!.GetValue<bool>());
        var reopened = await Read(await user.PostAsJsonAsync($"/api/support/tickets/{id}/reply", new { body = "Hâlâ oluyor" }));
        Assert.Equal("Open", reopened["status"]!.GetValue<string>());

        var noShot = new MultipartFormDataContent
        {
            { new StringContent("Suggestion"), "kind" }, { new StringContent("Karanlık tema"), "subject" }, { new StringContent("Daha koyu olsun") , "body" },
        };
        var plain = await Read(await user.PostAsync("/api/support/tickets", noShot));
        Assert.False(plain["hasScreenshot"]!.GetValue<bool>());
        Assert.Equal("Suggestion", plain["kind"]!.GetValue<string>());

        var stats = await Read(await admin.GetAsync("/api/admin/stats"));
        Assert.True(stats["openTickets"]!.GetValue<int>() >= 2);
    }

    // ------------------------------------------------------------------------------------------------ statistics, backups, settings

    [Fact]
    public async Task Statistics_count_workouts_and_popular_sports()
    {
        var (admin, _) = await Admin();
        var (user, _) = await _factory.RegisterAsync("stats_user");
        var sports = (await Read(await user.GetAsync("/api/sports"))).AsArray();
        var running = sports.First(s => s!["key"]!.GetValue<string>() == "running")!["id"]!.GetValue<Guid>();
        await Read(await user.PostAsJsonAsync("/api/workouts", new
        {
            clientId = "stats-1", sportId = running, startedAt = DateTimeOffset.UtcNow.AddHours(-1), durationSeconds = 1800, intensity = "Moderate",
            distanceMeters = 4000,
        }));

        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/stats")).StatusCode);
        var stats = await Read(await admin.GetAsync("/api/admin/stats?days=7"));
        Assert.Equal(7, stats["days"]!.AsArray().Count);
        var today = stats["days"]!.AsArray().Last()!;
        Assert.True(today["workouts"]!.GetValue<int>() >= 1);
        Assert.True(today["minutes"]!.GetValue<int>() >= 30);
        Assert.True(today["newUsers"]!.GetValue<int>() >= 1);
        Assert.True(stats["dailyActiveUsers"]!.GetValue<int>() >= 1);
        Assert.Contains(stats["popularSports"]!.AsArray(), s => s!["key"]!.GetValue<string>() == "running");
        Assert.True(stats["totalUsers"]!.GetValue<int>() >= 2);
    }

    [Fact]
    public async Task Backup_status_and_settings_are_admin_only()
    {
        var (admin, _) = await Admin();
        var (user, _) = await _factory.RegisterAsync("ops_settings_user");
        var backups = await Read(await admin.GetAsync("/api/admin/backups"));
        Assert.Equal("external", backups["mode"]!.GetValue<string>());
        Assert.Equal(14, backups["retentionDays"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/backups")).StatusCode);

        var settings = await Read(await admin.GetAsync("/api/admin/settings/admin-ops"));
        Assert.Equal(15, settings["viewAsMinutes"]!.GetValue<int>());
        settings["viewAsMinutes"] = 20;
        var saved = await Read(await admin.PutAsJsonAsync("/api/admin/settings/admin-ops", settings));
        Assert.Equal(20, saved["viewAsMinutes"]!.GetValue<int>());
        settings["viewAsMinutes"] = 0;
        Assert.Equal("SETTINGS_INVALID", await Code(await admin.PutAsJsonAsync("/api/admin/settings/admin-ops", settings)));
        settings["viewAsMinutes"] = 15;
        await Read(await admin.PutAsJsonAsync("/api/admin/settings/admin-ops", settings));
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/settings/admin-ops")).StatusCode);
    }
}
