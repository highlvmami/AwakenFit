using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AwakenFit.Tests.Api;

public sealed class CombatApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public CombatApiTests(AwakenFactory factory) => _factory = factory;

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code;

    private async Task<(HttpClient User, HttpClient Admin, Guid Id)> HunterAsync(string name)
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (u, auth) = await _factory.RegisterAsync(name);
        await Read(await u.GetAsync("/api/me/progress"));
        return (u, admin, auth.User.Id);
    }

    private static async Task RunAsync(HttpClient c, string clientId, int minutes = 30)
    {
        var sports = await Read(await c.GetAsync("/api/sports"));
        var run = sports.AsArray().First(s => s!["key"]!.GetValue<string>() == "running")!["id"]!.GetValue<Guid>();
        await Read(await c.PostAsJsonAsync("/api/workouts", new
        {
            clientId, sportId = run, startedAt = DateTimeOffset.UtcNow.AddMinutes(-minutes - 5), durationSeconds = minutes * 60, intensity = "Moderate",
            distanceMeters = 4000,
        }));
    }

    private static JsonNode Gate(JsonNode overview, string key) => overview["gates"]!.AsArray().First(g => g!["key"]!.GetValue<string>() == key)!;

    [Fact]
    public async Task Dungeons_are_grouped_by_class_and_end_with_a_boss_wave()
    {
        var (u, _, _) = await HunterAsync("cb_dungeon");
        var ov = await Read(await u.GetAsync("/api/combat/overview"));
        var gates = ov["gates"]!.AsArray();
        Assert.Contains(gates, g => g!["rank"]!.GetValue<string>() == "F");
        foreach (var rank in new[] { "F", "E", "D", "C", "B", "A", "S" })
            Assert.True(gates.Count(g => g!["rank"]!.GetValue<string>() == rank) >= 3, $"class {rank} should have at least 3 dungeons");
        foreach (var g in gates)
        {
            var waves = g!["waves"]!.AsArray();
            Assert.Equal(3, waves.Count);
            Assert.True(waves[^1]![0]!["boss"]!.GetValue<bool>(), g["key"] + " ends with its boss");
            Assert.Equal(1, waves[^1]!.AsArray().Count);
        }
        var forest = Gate(ov, "gate-f-silent-forest");
        Assert.Equal(6, forest["rankEntriesMax"]!.GetValue<int>());
        Assert.Equal(6, forest["rankEntriesLeft"]!.GetValue<int>());
        Assert.Equal("Cüce köyü", Gate(ov, "gate-c-dwarf-village")["name"]!["tr"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_gate_opens_after_training_and_its_battle_can_be_replayed()
    {
        var (u, _, _) = await HunterAsync("cb_gate");
        var ov = await Read(await u.GetAsync("/api/combat/overview"));
        Assert.Equal("E", ov["rank"]!.GetValue<string>());
        Assert.Equal("GATE_REQUIREMENT", Gate(ov, "gate-e-cave")["blocked"]!.GetValue<string>());
        Assert.Equal("GATE_REQUIREMENT", await Code(await u.PostAsync("/api/combat/gates/gate-e-cave/enter", null)));
        Assert.Equal("GATE_LEVEL", await Code(await u.PostAsync("/api/combat/gates/gate-s-abyss/enter", null)));
        Assert.Equal(HttpStatusCode.NotFound, (await u.PostAsync("/api/combat/gates/nope/enter", null)).StatusCode);

        await RunAsync(u, "cb-run-1");
        ov = await Read(await u.GetAsync("/api/combat/overview"));
        Assert.Null(Gate(ov, "gate-e-cave")["blocked"]);
        var goldBefore = (await Read(await u.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>();

        var battle = await Read(await u.PostAsync("/api/combat/gates/gate-e-cave/enter", null));
        Assert.Equal("gate", battle["kind"]!.GetValue<string>());
        Assert.Equal(3, battle["waves"]!.AsArray().Count);
        var log = battle["log"]!.AsArray();
        Assert.NotEmpty(log);
        Assert.Equal("Wave", log[0]!["action"]!.GetValue<string>());
        Assert.Equal("hero", battle["hero"]!["id"]!.GetValue<string>());

        var won = battle["won"]!.GetValue<bool>();
        var gold = (await Read(await u.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>();
        Assert.Equal(goldBefore + (won ? 60 : 0), gold);
        var codex = await Read(await u.GetAsync("/api/combat/codex"));
        var monsters = codex["categories"]!.AsArray().First(c => c!["kind"]!.GetValue<string>() == "monster")!;
        Assert.True(monsters["found"]!.GetValue<int>() > 0);

        var replay = await Read(await u.GetAsync($"/api/combat/battles/{battle["id"]}"));
        Assert.Equal(log.Count, replay["log"]!.AsArray().Count);
        Assert.Single((await Read(await u.GetAsync("/api/combat/battles"))).AsArray());

        // Other hunters cannot read the battle.
        var (other, _, _) = await HunterAsync("cb_gate_other");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/combat/battles/{battle["id"]}")).StatusCode);
    }

    [Fact]
    public async Task Skills_classes_and_titles_follow_their_rules()
    {
        var (u, admin, id) = await HunterAsync("cb_class");
        var tree = await Read(await u.GetAsync("/api/combat/skills"));
        Assert.Equal(0, tree["free"]!.GetValue<int>());
        Assert.Equal("SKILL_POINTS", await Code(await u.PostAsync("/api/combat/skills/power-strike/learn", null)));
        Assert.Equal("SKILL_UNKNOWN", await Code(await u.PostAsync("/api/combat/skills/nope/learn", null)));
        Assert.Equal("CLASS_LEVEL", await Code(await u.PostAsJsonAsync("/api/combat/awaken", new { classKey = "warrior" })));

        await Read(await admin.PutAsJsonAsync($"/api/admin/users/{id}/progress", new { totalXp = 400_000, reason = "test" }));
        var level = (await Read(await u.GetAsync("/api/me/progress")))["level"]!.GetValue<int>();
        Assert.True(level >= 20, $"level {level}");

        tree = await Read(await u.PostAsync("/api/combat/skills/power-strike/learn", null));
        Assert.Contains("power-strike", tree["equipped"]!.AsArray().Select(x => x!.GetValue<string>()));
        Assert.Equal("SKILL_CLASS", await Code(await u.PostAsync("/api/combat/skills/warrior-cleave/learn", null)));

        var classes = await Read(await u.PostAsJsonAsync("/api/combat/awaken", new { classKey = "warrior" }));
        Assert.Equal("warrior", classes["current"]!.GetValue<string>());
        await Read(await u.PostAsync("/api/combat/skills/warrior-cleave/learn", null));
        await Read(await u.PostAsync("/api/combat/skills/warrior-might/learn", null));
        var str = (await Read(await u.GetAsync("/api/me/progress")))["stats"]!.AsArray().First(s => s!["code"]!.GetValue<string>() == "STR")!;
        Assert.Equal(5 + 2, str["class"]!.GetValue<int>());
        Assert.Equal("SKILL_EQUIP", await Code(await u.PutAsJsonAsync("/api/combat/skills/equipped", new { skills = new[] { "warrior-might" } })));

        // Changing class costs diamonds and drops the old class' skills.
        Assert.Equal("WALLET_NOT_ENOUGH", await Code(await u.PostAsJsonAsync("/api/combat/awaken", new { classKey = "mage" })));
        await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/wallet", new { gold = 0, diamonds = 60, reason = "test" }));
        await Read(await u.PostAsJsonAsync("/api/combat/awaken", new { classKey = "mage" }));
        tree = await Read(await u.GetAsync("/api/combat/skills"));
        Assert.Equal("mage", tree["classKey"]!.GetValue<string>());
        Assert.DoesNotContain(tree["skills"]!.AsArray(), s => s!["key"]!.GetValue<string>() == "warrior-cleave");
        Assert.Equal(1, tree["spent"]!.GetValue<int>());
        Assert.Equal(10, (await Read(await u.GetAsync("/api/me/inventory")))["diamonds"]!.GetValue<long>());

        // A9 — rank titles unlock with the rank; worn titles add their stats.
        Assert.Equal("TITLE_LOCKED", await Code(await u.PutAsJsonAsync("/api/combat/title", new { key = "title-d-hunter" })));
        var adminView = await Read(await admin.PutAsJsonAsync($"/api/admin/users/{id}/combat", new { rank = "D", reason = "test" }));
        Assert.Equal("D", adminView["rank"]!.GetValue<string>());
        var titles = await Read(await u.PutAsJsonAsync("/api/combat/title", new { key = "title-d-hunter" }));
        Assert.Equal("title-d-hunter", titles["active"]!.GetValue<string>());
        var end = (await Read(await u.GetAsync("/api/me/progress")))["stats"]!.AsArray().First(s => s!["code"]!.GetValue<string>() == "END")!;
        Assert.Equal(1, end["title"]!.GetValue<int>());
        Assert.Equal("D", (await Read(await u.GetAsync("/api/me/character")))["visual"]!["rank"]!.GetValue<string>());
    }

    [Fact]
    public async Task Exam_needs_level_and_training_and_admin_tools_validate()
    {
        var (u, admin, id) = await HunterAsync("cb_exam");
        var ov = await Read(await u.GetAsync("/api/combat/overview"));
        Assert.Equal("D", ov["exam"]!["rank"]!.GetValue<string>());
        Assert.Equal("EXAM_LEVEL", await Code(await u.PostAsync("/api/combat/exam", null)));
        await Read(await admin.PutAsJsonAsync($"/api/admin/users/{id}/progress", new { totalXp = 60_000, reason = "test" }));
        Assert.Equal("EXAM_REQUIREMENT", await Code(await u.PostAsync("/api/combat/exam", null)));

        var balance = await Read(await admin.GetAsync("/api/admin/combat/balance"));
        balance["maxPotionsPerBattle"] = 99;
        Assert.Equal("COMBAT_INVALID", await Code(await admin.PutAsJsonAsync("/api/admin/combat/balance", balance)));

        var sim = await Read(await admin.PostAsJsonAsync("/api/admin/combat/simulate", new { kind = "gate", key = "gate-e-cave", level = 10, stat = 10, runs = 50 }));
        Assert.InRange(sim["winRate"]!.GetValue<double>(), 50, 100);
        sim = await Read(await admin.PostAsJsonAsync("/api/admin/combat/simulate", new { kind = "boss", key = "boss-orc-warlord", userId = id, runs = 20 }));
        Assert.Equal(2, sim["waves"]!.AsArray().Count);
        Assert.Equal("COMBAT_INVALID", await Code(await admin.PostAsJsonAsync("/api/admin/combat/simulate", new { kind = "gate", key = "nope" })));

        var dash = await Read(await admin.GetAsync("/api/admin/combat/dashboard"));
        Assert.True(dash["ranks"]!["E"]!.GetValue<int>() >= 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await u.GetAsync("/api/admin/combat/balance")).StatusCode);
    }
}
