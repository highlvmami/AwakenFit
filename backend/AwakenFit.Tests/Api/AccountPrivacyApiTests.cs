using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwakenFit.Application.Auth;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Tests.Api;

/// <summary>Stage 14 — Google sign-in completion (G7), data export and account deletion (G8), demo mode (R1).</summary>
public sealed class AccountPrivacyApiTests : IClassFixture<AwakenFactory>
{
    private readonly AwakenFactory _factory;

    public AccountPrivacyApiTests(AwakenFactory factory) => _factory = factory;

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

    private async Task SetFlagAsync(string key, bool enabled)
    {
        var (admin, _) = await Admin();
        (await admin.PutAsJsonAsync($"/api/admin/feature-flags/{key}", new
        {
            key, description = key, enabled, rolloutPercent = 100, allowedRoles = Array.Empty<string>(), allowedUserIds = Array.Empty<Guid>(),
        })).EnsureSuccessStatusCode();
    }

    private HttpClient Bearer(string token)
    {
        var c = _factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    // ------------------------------------------------------------------------------------------------ G7

    [Fact]
    public async Task Google_sign_up_asks_for_privacy_then_a_username_once_and_supports_linking()
    {
        await SetFlagAsync("auth.google", true);
        var anon = _factory.CreateClient();
        var first = await anon.PostAsJsonAsync("/api/auth/google", new { idToken = "google|sub-new|newbie@gmail.com|1" });
        Assert.Equal("PRIVACY_NOT_ACCEPTED", await Code(first));

        var auth = await Read(await anon.PostAsJsonAsync("/api/auth/google",
            new { idToken = "google|sub-new|newbie@gmail.com|1", acceptPrivacy = true, language = "en" }));
        var user = auth["user"]!;
        Assert.True(user["needsUserName"]!.GetValue<bool>());
        Assert.False(user["hasPassword"]!.GetValue<bool>());
        Assert.True(user["googleLinked"]!.GetValue<bool>());
        Assert.Equal("en", user["preferredLanguage"]!.GetValue<string>());
        var c = Bearer(auth["accessToken"]!.GetValue<string>());

        Assert.Equal("INVALID_USERNAME", await Code(await c.PutAsJsonAsync("/api/me/username", new { userName = "x" })));
        var named = await Read(await c.PutAsJsonAsync("/api/me/username", new { userName = "google_hunter" }));
        Assert.Equal("google_hunter", named["userName"]!.GetValue<string>());
        Assert.False(named["needsUserName"]!.GetValue<bool>());
        Assert.Equal("USERNAME_ALREADY_CHOSEN", await Code(await c.PutAsJsonAsync("/api/me/username", new { userName = "another_name" })));

        // Signing in again with the same Google account finds the same user.
        var again = await Read(await anon.PostAsJsonAsync("/api/auth/google", new { idToken = "google|sub-new|newbie@gmail.com|1" }));
        Assert.Equal(user["id"]!.GetValue<Guid>(), again["user"]!["id"]!.GetValue<Guid>());

        Assert.Equal("GOOGLE_UNLINK_NEEDS_PASSWORD", await Code(await c.DeleteAsync("/api/me/google")));
        Assert.True((await Read(await c.PostAsJsonAsync("/api/me/password/set", new { newPassword = "Hunter123" })))["hasPassword"]!.GetValue<bool>());
        Assert.Equal("PASSWORD_ALREADY_SET", await Code(await c.PostAsJsonAsync("/api/me/password/set", new { newPassword = "Hunter456" })));
        Assert.False((await Read(await c.DeleteAsync("/api/me/google")))["googleLinked"]!.GetValue<bool>());
        await _factory.SignInAsync("google_hunter", "Hunter123");

        // A password account links Google; nobody else can take that Google account.
        var (owner, _) = await _factory.RegisterAsync("link_owner");
        Assert.True((await Read(await owner.PostAsJsonAsync("/api/me/google", new { idToken = "google|sub-link|link_owner@example.com|1" })))
            ["googleLinked"]!.GetValue<bool>());
        var (thief, _) = await _factory.RegisterAsync("link_thief");
        Assert.Equal("GOOGLE_ALREADY_LINKED", await Code(await thief.PostAsJsonAsync("/api/me/google",
            new { idToken = "google|sub-link|x@example.com|1" })));

        // An unverified Google e-mail never takes over an existing account.
        await _factory.RegisterAsync("plain_owner");
        Assert.Equal("EMAIL_TAKEN_LINK_GOOGLE", await Code(await anon.PostAsJsonAsync("/api/auth/google",
            new { idToken = "google|sub-other|plain_owner@example.com|0", acceptPrivacy = true })));
    }

    // ------------------------------------------------------------------------------------------------ G8 export

    [Fact]
    public async Task Export_contains_the_users_data_without_secrets_and_is_rate_limited()
    {
        var (c, auth) = await _factory.RegisterAsync("export_user");
        var sports = (await Read(await c.GetAsync("/api/sports"))).AsArray();
        var running = sports.First(s => s!["key"]!.GetValue<string>() == "running")!["id"]!.GetValue<Guid>();
        await Read(await c.PostAsJsonAsync("/api/workouts", new
        {
            clientId = "export-1", sportId = running, startedAt = DateTimeOffset.UtcNow.AddHours(-2), durationSeconds = 1500, intensity = "Moderate",
            distanceMeters = 3000,
        }));

        var res = await c.GetAsync("/api/me/export");
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, text);
        Assert.Contains("attachment", res.Content.Headers.ContentDisposition?.ToString() ?? "");
        var json = JsonNode.Parse(text)!;
        Assert.Equal("export_user", json["account"]!["userName"]!.GetValue<string>());
        Assert.Single(json["workouts"]!.AsArray());
        Assert.NotNull(json["userSessions"]);
        Assert.DoesNotContain("refreshTokenHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(auth.RefreshToken, text);

        Assert.Equal("EXPORT_TOO_OFTEN", await Code(await c.GetAsync("/api/me/export")));
    }

    // ------------------------------------------------------------------------------------------------ G8 deletion

    [Fact]
    public async Task Deletion_waits_can_be_cancelled_and_then_removes_everything()
    {
        var (c, auth) = await _factory.RegisterAsync("leaving_user");
        var (other, _) = await _factory.SignInAsync("leaving_user", "Hunter123"); // a second device
        var uid = auth.User.Id;
        var sports = (await Read(await c.GetAsync("/api/sports"))).AsArray();
        var running = sports.First(s => s!["key"]!.GetValue<string>() == "running")!["id"]!.GetValue<Guid>();
        await Read(await c.PostAsJsonAsync("/api/workouts", new
        {
            clientId = "leave-1", sportId = running, startedAt = DateTimeOffset.UtcNow.AddHours(-2), durationSeconds = 1500, intensity = "Moderate",
            distanceMeters = 3000,
        }));

        Assert.Equal("PASSWORD_WRONG", await Code(await c.PostAsJsonAsync("/api/me/deletion", new { password = "nope" })));
        var pending = await Read(await c.PostAsJsonAsync("/api/me/deletion", new { password = "Hunter123", reason = "Ara veriyorum" }));
        Assert.True(pending["pending"]!.GetValue<bool>());
        var when = pending["scheduledFor"]!.GetValue<DateTimeOffset>();
        Assert.InRange(when, DateTimeOffset.UtcNow.AddDays(6.9), DateTimeOffset.UtcNow.AddDays(7.1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/me/progress")).StatusCode); // other devices signed out
        Assert.NotNull((await Read(await c.GetAsync("/api/auth/me")))["deletionScheduledFor"]);

        Assert.False((await Read(await c.DeleteAsync("/api/me/deletion")))["pending"]!.GetValue<bool>());
        Assert.Equal("DELETION_NOT_PENDING", await Code(await c.DeleteAsync("/api/me/deletion")));
        await Read(await c.PostAsJsonAsync("/api/me/deletion", new { password = "Hunter123" }));

        // Nothing happens before the date.
        using (var scope = _factory.Services.CreateScope())
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<IAccountDeletionJobs>().RunDueAsync());

        // Move the date into the past and run the job.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var d = await db.AccountDeletions.FirstAsync(x => x.UserId == uid && x.CancelledAt == null && x.CompletedAt == null);
            db.Entry(d).Property(x => x.ScheduledFor).CurrentValue = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IAccountDeletionJobs>().RunDueAsync());
        }
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Users.AnyAsync(u => u.Id == uid));
            Assert.False(await db.Workouts.AnyAsync(w => w.UserId == uid));
            Assert.False(await db.UserSessions.AnyAsync(s => s.UserId == uid));
            Assert.NotNull((await db.AccountDeletions.FirstAsync(x => x.UserId == uid && x.CompletedAt != null)).CompletedAt);
        }
        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { login = "leaving_user", password = "Hunter123" });
        Assert.Equal("INVALID_CREDENTIALS", await Code(login));

        var (admin, _) = await Admin();
        var list = await Read(await admin.GetAsync("/api/admin/deletions?pendingOnly=false"));
        Assert.Contains(list["items"]!.AsArray(), d => d!["userId"]!.GetValue<Guid>() == uid && d["completedAt"] is not null);
    }

    [Fact]
    public async Task Leader_deletion_hands_the_guild_on()
    {
        var (_, leaderAuth) = await _factory.RegisterAsync("guild_leaver");
        var (_, memberAuth) = await _factory.RegisterAsync("guild_heir");
        var now = DateTimeOffset.UtcNow;
        Guid guildId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var guild = AwakenFit.Domain.Competition.Guild.Create(leaderAuth.User.Id, "Mirasçılar", "MRS", null, null,
                AwakenFit.Domain.Competition.GuildJoinPolicy.Open, 1, now);
            var room = AwakenFit.Domain.Social.Conversation.ForGuild(guild.Id, leaderAuth.User.Id, now);
            guild.AttachConversation(room.Id);
            db.Conversations.Add(room);
            db.Guilds.Add(guild);
            db.GuildMembers.Add(AwakenFit.Domain.Competition.GuildMember.Create(guild.Id, leaderAuth.User.Id, AwakenFit.Domain.Competition.GuildRole.Leader, now));
            db.GuildMembers.Add(AwakenFit.Domain.Competition.GuildMember.Create(guild.Id, memberAuth.User.Id, AwakenFit.Domain.Competition.GuildRole.Member,
                now.AddMinutes(1)));
            await db.SaveChangesAsync();
            guildId = guild.Id;
        }

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IAccountPurger>().PurgeAsync(leaderAuth.User.Id);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var guild = await db.Guilds.AsNoTracking().FirstAsync(g => g.Id == guildId);
            Assert.Equal(memberAuth.User.Id, guild.LeaderId);
            Assert.Equal(AwakenFit.Domain.Competition.GuildRole.Leader,
                (await db.GuildMembers.AsNoTracking().FirstAsync(m => m.UserId == memberAuth.User.Id)).Role);
            Assert.False(await db.GuildMembers.AnyAsync(m => m.UserId == leaderAuth.User.Id));
        }
    }

    // ------------------------------------------------------------------------------------------------ R1 demo

    [Fact]
    public async Task Demo_button_needs_the_flag_builds_a_rich_account_and_locks_private_actions()
    {
        var anon = _factory.CreateClient();
        Assert.False((await Read(await anon.GetAsync("/api/auth/demo")))["enabled"]!.GetValue<bool>());
        Assert.Equal("FEATURE_DISABLED", await Code(await anon.PostAsync("/api/auth/demo", null)));

        await SetFlagAsync("auth.demo", true);
        Assert.True((await Read(await anon.GetAsync("/api/auth/demo")))["enabled"]!.GetValue<bool>());
        var auth = await Read(await anon.PostAsync("/api/auth/demo", null));
        Assert.True(auth["user"]!["isDemo"]!.GetValue<bool>());
        Assert.Equal("demo", auth["user"]!["userName"]!.GetValue<string>());
        var demo = Bearer(auth["accessToken"]!.GetValue<string>());

        var workouts = await Read(await demo.GetAsync("/api/workouts?pageSize=100"));
        Assert.True(workouts["totalCount"]!.GetValue<int>() >= 10);
        var progress = await Read(await demo.GetAsync("/api/me/progress"));
        Assert.True(progress["level"]!.GetValue<int>() > 1);
        Assert.True((await Read(await demo.GetAsync("/api/social/friends"))).ToJsonString().Contains("demo_ayse"));

        Assert.Equal("DEMO_LOCKED", await Code(await demo.PostAsJsonAsync("/api/me/password",
            new { currentPassword = "x", newPassword = "Hunter999" })));
        Assert.Equal("DEMO_LOCKED", await Code(await demo.GetAsync("/api/me/export")));
        Assert.Equal("DEMO_LOCKED", await Code(await demo.PostAsJsonAsync("/api/me/deletion", new { password = "x" })));

        // A second tap reuses the same account.
        var again = await Read(await anon.PostAsync("/api/auth/demo", null));
        Assert.Equal(auth["user"]!["id"]!.GetValue<Guid>(), again["user"]!["id"]!.GetValue<Guid>());

        var (admin, _) = await Admin();
        var status = await Read(await admin.GetAsync("/api/admin/demo"));
        Assert.True(status["ready"]!.GetValue<bool>());
        var reset = await Read(await admin.PostAsync("/api/admin/demo/reset", null));
        Assert.True(reset["ready"]!.GetValue<bool>());
        var after = await Read(await anon.PostAsync("/api/auth/demo", null));
        Assert.NotEqual(auth["user"]!["id"]!.GetValue<Guid>(), after["user"]!["id"]!.GetValue<Guid>());
        Assert.Equal(HttpStatusCode.Unauthorized, (await demo.GetAsync("/api/me/progress")).StatusCode); // old demo sessions are gone

        await SetFlagAsync("auth.demo", false);
    }
}
