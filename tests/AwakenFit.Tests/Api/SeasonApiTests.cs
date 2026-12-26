using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Tests.Api;

/// <summary>Stage 12 — seasons and the free pass (E4), events (F1) and prestige (J5).</summary>
public sealed class SeasonApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public SeasonApiTests(AwakenFactory factory) => _factory = factory;

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return string.IsNullOrEmpty(body) ? new JsonObject() : JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code;

    private static async Task<Guid> Running(HttpClient c)
    {
        var sports = (await Read(await c.GetAsync("/api/sports"))).AsArray();
        return sports.First(s => s!["key"]!.GetValue<string>() == "running")!["id"]!.GetValue<Guid>();
    }

    private static object Run(string clientId, Guid sport, DateTimeOffset start) => new
    {
        clientId, sportId = sport, startedAt = start, durationSeconds = 1800, intensity = "Hard", distanceMeters = 5000,
    };

    private Task<(HttpClient Client, AuthBody Auth)> Admin() => _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);

    [Fact]
    public async Task Season_pass_tiers_come_from_training_and_are_claimed_once()
    {
        var (admin, _) = await Admin();
        var start = DateTimeOffset.UtcNow.AddHours(-6);
        var body = new
        {
            key = "test-season", name = new { tr = "Test sezonu", en = "Test season" }, icon = "🧪", color = "#22c55e", startsAt = start,
            endsAt = start.AddDays(30), xpPerTier = 20,
            tiers = new[]
            {
                new { tier = 1, reward = new { gold = 100 } }, new { tier = 2, reward = new { gold = 200 } }, new { tier = 3, reward = new { gold = 300 } },
            },
            repeatReward = new { gold = 1 },
        };
        var (user, _) = await _factory.RegisterAsync("season_user");
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync("/api/admin/seasons", body)).StatusCode);
        var season = await Read(await admin.PostAsJsonAsync("/api/admin/seasons", body));
        var seasonId = season["id"]!.GetValue<Guid>();
        Assert.Equal("SEASON_OVERLAP", await Code(await admin.PostAsJsonAsync("/api/admin/seasons", body with { key = "test-season-2" })));
        Assert.Equal("SEASON_STARTED", await Code(await admin.DeleteAsync($"/api/admin/seasons/{seasonId}")));

        var before = await Read(await user.GetAsync("/api/seasons"));
        Assert.Equal(0, before["current"]!["seasonXp"]!.GetValue<long>());
        Assert.Equal("SEASON_NOTHING_TO_CLAIM", await Code(await user.PostAsync($"/api/seasons/{seasonId}/claim", null)));

        var run = await Running(user);
        await Read(await user.PostAsJsonAsync("/api/workouts", Run("s-1", run, DateTimeOffset.UtcNow.AddHours(-2))));
        var after = await Read(await user.GetAsync("/api/seasons"));
        var current = after["current"]!;
        Assert.True(current["seasonXp"]!.GetValue<long>() >= 60);
        Assert.Equal(3, current["tier"]!.GetValue<int>());
        Assert.Contains(current["claimable"]!.AsArray(), k => k!.GetValue<string>() == "tier-3");

        var goldBefore = (await Read(await user.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>();
        var claim = await Read(await user.PostAsync($"/api/seasons/{seasonId}/claim", null));
        var claimed = claim["claimed"]!.AsArray().Select(x => x!.GetValue<string>()).ToList();
        Assert.Contains("tier-1", claimed);
        var repeats = claimed.Count(k => k.StartsWith("repeat-"));
        Assert.Equal(600 + repeats, claim["total"]!["gold"]!.GetValue<long>());
        Assert.Equal(goldBefore + 600 + repeats, (await Read(await user.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>());
        Assert.Empty(claim["season"]!["claimable"]!.AsArray());
        Assert.Equal("SEASON_NOTHING_TO_CLAIM", await Code(await user.PostAsync($"/api/seasons/{seasonId}/claim", null)));
    }

    [Fact]
    public async Task Event_quests_pay_out_by_themselves_and_unlock_event_cosmetics()
    {
        var (admin, _) = await Admin();
        var start = DateTimeOffset.UtcNow.AddHours(-6);
        await Read(await admin.PostAsJsonAsync("/api/admin/seasons/events", new
        {
            key = "first-gate", name = new { tr = "İlk Kapı", en = "First Gate" }, startsAt = start, endsAt = start.AddDays(7), xpMultiplier = 1.2,
            quests = new object[]
            {
                new { key = "one-run", name = new { tr = "Bir koşu" }, metric = "SportWorkouts", sportKey = "running", target = 1, reward = new { xp = 50, diamonds = 3 } },
                new { key = "ten-runs", name = new { tr = "On koşu" }, metric = "Workouts", target = 10, reward = new { xp = 500 } },
            },
        }));
        Assert.Equal("EVENT_KEY_TAKEN", await Code(await admin.PostAsJsonAsync("/api/admin/seasons/events", new
        {
            key = "first-gate", name = new { tr = "Tekrar" }, startsAt = start, endsAt = start.AddDays(1), xpMultiplier = 1, quests = Array.Empty<object>(),
        })));

        var (user, auth) = await _factory.RegisterAsync("event_user");
        var character = await Read(await user.GetAsync("/api/me/character"));
        Assert.False(character["parts"]!.AsArray().First(p => p!["key"]!.GetValue<string>() == "frame-first-gate")!["unlocked"]!.GetValue<bool>());

        await Read(await user.PostAsJsonAsync("/api/workouts", Run("e-1", await Running(user), DateTimeOffset.UtcNow.AddHours(-1))));
        var overview = await Read(await user.GetAsync("/api/seasons"));
        var ev = overview["events"]!.AsArray().First(e => e!["key"]!.GetValue<string>() == "first-gate")!;
        Assert.Equal("Running", ev["status"]!.GetValue<string>());
        Assert.True(ev["participated"]!.GetValue<bool>());
        Assert.True(ev["quests"]![0]!["completed"]!.GetValue<bool>());
        Assert.False(ev["quests"]![1]!["completed"]!.GetValue<bool>());
        Assert.Equal(1, ev["quests"]![1]!["progress"]!.GetValue<double>());

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.RewardGrants.CountAsync(g => g.UserId == auth.User.Id && g.Kind == "event-quest"));
        }
        var notes = await Read(await user.GetAsync("/api/notifications"));
        Assert.Contains(notes["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "event");

        character = await Read(await user.GetAsync("/api/me/character"));
        Assert.True(character["parts"]!.AsArray().First(p => p!["key"]!.GetValue<string>() == "frame-first-gate")!["unlocked"]!.GetValue<bool>());

        var board = await Read(await user.GetAsync("/api/seasons/events/first-gate/leaderboard"));
        Assert.Equal(auth.User.Id, board["me"]!["user"]!["id"]!.GetValue<Guid>());
        Assert.Equal(HttpStatusCode.NotFound, (await user.GetAsync("/api/seasons/events/nope")).StatusCode);
    }

    [Fact]
    public async Task Prestige_resets_the_level_for_a_lasting_bonus_frame_and_title()
    {
        var (admin, _) = await Admin();
        var settings = await Read(await admin.GetAsync("/api/admin/seasons/settings"));
        settings["prestige"]!["requiredLevel"] = 5;
        await Read(await admin.PutAsJsonAsync("/api/admin/seasons/settings", settings));

        var (user, auth) = await _factory.RegisterAsync("prestige_user");
        Assert.False((await Read(await user.GetAsync("/api/seasons/prestige")))["canPrestige"]!.GetValue<bool>());
        Assert.Equal("PRESTIGE_LEVEL_LOW", await Code(await user.PostAsync("/api/seasons/prestige", null)));

        await Read(await admin.PutAsJsonAsync($"/api/admin/users/{auth.User.Id}/progress", new { totalXp = 60_000, reason = "test" }));
        var info = await Read(await user.GetAsync("/api/seasons/prestige"));
        Assert.True(info["canPrestige"]!.GetValue<bool>());
        var levelBefore = info["level"]!.GetValue<int>();

        var done = await Read(await user.PostAsync("/api/seasons/prestige", null));
        Assert.Equal(1, done["prestige"]!.GetValue<int>());
        // Back to the bottom (quest rewards granted right after can add a level or two).
        Assert.InRange(done["level"]!.GetValue<int>(), 1, 3);
        Assert.Equal(levelBefore, done["history"]![0]!["level"]!.GetValue<int>());
        Assert.Equal(0.02, done["xpBonus"]!.GetValue<double>(), 4);

        var progress = await Read(await user.GetAsync("/api/me/progress"));
        Assert.Equal(1, progress["prestige"]!.GetValue<int>());
        Assert.True(progress["level"]!.GetValue<int>() < levelBefore);
        Assert.True(progress["lifetimeXp"]!.GetValue<long>() >= 60_000);
        Assert.True(progress["diamonds"]!.GetValue<long>() >= 50);
        Assert.Equal("PRESTIGE_LEVEL_LOW", await Code(await user.PostAsync("/api/seasons/prestige", null)));

        var character = await Read(await user.GetAsync("/api/me/character"));
        Assert.True(character["parts"]!.AsArray().First(p => p!["key"]!.GetValue<string>() == "frame-prestige")!["unlocked"]!.GetValue<bool>());
        var titles = await Read(await user.GetAsync("/api/combat/titles"));
        Assert.True(titles["titles"]!.AsArray().First(t => t!["key"]!.GetValue<string>() == "title-prestige")!["unlocked"]!.GetValue<bool>());
    }
}
