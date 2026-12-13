using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AwakenFit.Tests.Api;

public sealed class EconomyApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public EconomyApiTests(AwakenFactory factory) => _factory = factory;

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code;

    private async Task<(HttpClient User, HttpClient Admin, Guid Id)> RichHunterAsync(string name, long gold = 5000, long diamonds = 0)
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (u, auth) = await _factory.RegisterAsync(name);
        await Read(await u.GetAsync("/api/me/progress"));
        if (gold != 0 || diamonds != 0)
            await Read(await admin.PostAsJsonAsync($"/api/admin/users/{auth.User.Id}/wallet", new { gold, diamonds, reason = "test" }));
        return (u, admin, auth.User.Id);
    }

    private static JsonNode Item(JsonNode inventory, string key) =>
        inventory["items"]!.AsArray().First(i => i!["itemKey"]!.GetValue<string>() == key)!;

    [Fact]
    public async Task Collection_lists_every_item_and_marks_what_the_hunter_held()
    {
        var (u, _, _) = await RichHunterAsync("eco_collection");
        var before = await Read(await u.GetAsync("/api/me/collection"));
        var total = before["items"]!.AsArray().Count;
        Assert.True(total > 50);
        Assert.Equal(0, before["ownedCount"]!.GetValue<int>());
        await Read(await u.PostAsJsonAsync("/api/market/offer-wooden-sword/buy", new { count = 1 }));
        var after = await Read(await u.GetAsync("/api/me/collection"));
        Assert.Equal(total, after["items"]!.AsArray().Count);
        Assert.Equal(1, after["ownedCount"]!.GetValue<int>());
        Assert.True(after["items"]!.AsArray().First(i => i!["item"]!["key"]!.GetValue<string>() == "gear-wooden-sword")!["owned"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Buying_and_wearing_gear_changes_stats_and_the_character()
    {
        var (u, _, _) = await RichHunterAsync("eco_gear");
        var market = await Read(await u.GetAsync("/api/market"));
        Assert.Equal(5000, market["gold"]!.GetValue<long>());
        Assert.Contains(market["offers"]!.AsArray(), o => o!["key"]!.GetValue<string>() == "offer-wooden-sword");

        var offersNow = market["offers"]!.AsArray().ToDictionary(o => o!["key"]!.GetValue<string>(), o => o!["basePrice"]!["gold"]!.GetValue<long>());
        Assert.Equal(240, offersNow["offer-wooden-sword"]);
        Assert.Equal(360, offersNow["offer-trainee-shirt"]);
        await Read(await u.PostAsJsonAsync("/api/market/offer-wooden-sword/buy", new { count = 1 }));
        var inv = await Read(await u.PostAsJsonAsync("/api/market/offer-trainee-shirt/buy", new { count = 1 }));
        Assert.Equal(5000 - 240 - 360, inv["gold"]!.GetValue<long>());

        var sword = Item(inv, "gear-wooden-sword")["id"]!.GetValue<Guid>();
        var shirt = Item(inv, "trainee-shirt")["id"]!.GetValue<Guid>();
        await Read(await u.PostAsJsonAsync("/api/me/inventory/equip", new { itemId = sword }));
        inv = await Read(await u.PostAsJsonAsync("/api/me/inventory/equip", new { itemId = shirt }));
        Assert.Equal(sword, inv["loadout"]!["equipped"]!["weapon"]!.GetValue<Guid>());

        var progress = await Read(await u.GetAsync("/api/me/progress"));
        var str = progress["stats"]!.AsArray().First(s => s!["code"]!.GetValue<string>() == "STR")!;
        Assert.Equal(2, str["equipment"]!.GetValue<int>());
        var dmg = progress["derived"]!.AsArray().First(d => d!["key"]!.GetValue<string>() == "physicalDamage")!;
        Assert.Contains(dmg["parts"]!.AsArray(), p => p!["source"]!.GetValue<string>() == "equipment" && p["amount"]!.GetValue<double>() == 5);

        var character = await Read(await u.GetAsync("/api/me/character"));
        Assert.Equal("weapon-sword-wood", character["gear"]!["weapon"]!["part"]!.GetValue<string>());
        Assert.Equal("torso-tshirt", character["gear"]!["torso"]!["part"]!.GetValue<string>());

        // C4 — a cosmetic covers the look; hiding gear keeps the stats.
        inv = await Read(await u.PostAsJsonAsync("/api/market/offer-red-joggers/buy", new { count = 1 }));
        await Read(await u.PostAsJsonAsync("/api/me/inventory/equip", new { itemId = Item(inv, "cos-red-joggers")["id"]!.GetValue<Guid>() }));
        await Read(await u.PutAsJsonAsync("/api/me/inventory/show-gear", new { show = false }));
        character = await Read(await u.GetAsync("/api/me/character"));
        Assert.Null(character["gear"]!["weapon"]);
        Assert.True(character["gear"]!["legs"]!["cosmetic"]!.GetValue<bool>());
        progress = await Read(await u.GetAsync("/api/me/progress"));
        Assert.Equal(2, progress["stats"]!.AsArray().First(s => s!["code"]!.GetValue<string>() == "STR")!["equipment"]!.GetValue<int>());

        // Worn items cannot be sold until taken off.
        Assert.Equal("ITEM_IN_USE", await Code(await u.PostAsJsonAsync($"/api/me/inventory/{sword}/sell", new { quantity = 1 })));
        await Read(await u.PostAsJsonAsync("/api/me/inventory/unequip", new { slot = "weapon", cosmetic = false }));
        var before = (await Read(await u.GetAsync("/api/me/inventory")))["gold"]!.GetValue<long>();
        inv = await Read(await u.PostAsJsonAsync($"/api/me/inventory/{sword}/sell", new { quantity = 1 }));
        Assert.Equal(before + 12, inv["gold"]!.GetValue<long>()); // 40 × 0.3
    }

    [Fact]
    public async Task Market_refuses_what_the_user_cannot_buy()
    {
        var (u, _, _) = await RichHunterAsync("eco_poor", gold: 100);
        Assert.Equal("WALLET_NOT_ENOUGH", await Code(await u.PostAsJsonAsync("/api/market/offer-chest-wooden/buy", new { count = 1 })));
        Assert.Equal("MARKET_LOCKED", await Code(await u.PostAsJsonAsync("/api/market/offer-knight-plate/buy", new { count = 1 })));
        Assert.Equal(HttpStatusCode.NotFound, (await u.PostAsJsonAsync("/api/market/nope/buy", new { count = 1 })).StatusCode);

        var market = await Read(await u.GetAsync("/api/market"));
        var today = market["rotation"]!.AsArray().Select(o => o!["key"]!.GetValue<string>()).ToHashSet();
        Assert.Equal(4, today.Count);
        foreach (var o in market["rotation"]!.AsArray())
            Assert.True(o!["price"]!["gold"]!.GetValue<long>() <= o["basePrice"]!["gold"]!.GetValue<long>());
        var notToday = new[] { "rot-xp-potion", "rot-necklace-sage", "rot-wind-shoes", "rot-crimson-coat", "rot-chest-golden" }.First(k => !today.Contains(k));
        Assert.Equal("MARKET_NOT_TODAY", await Code(await u.PostAsJsonAsync($"/api/market/{notToday}/buy", new { count = 1 })));

        // Daily limit: one streak shield a day.
        var (r, _, _) = await RichHunterAsync("eco_limit");
        await Read(await r.PostAsJsonAsync("/api/market/offer-shield/buy", new { count = 1 }));
        Assert.Equal("MARKET_LIMIT", await Code(await r.PostAsJsonAsync("/api/market/offer-shield/buy", new { count = 1 })));
    }

    [Fact]
    public async Task Chests_show_odds_and_open_on_the_server()
    {
        var (u, admin, id) = await RichHunterAsync("eco_chest", gold: 0);
        var odds = await Read(await u.GetAsync("/api/chests/chest-wooden/odds"));
        Assert.Equal(100, odds["odds"]!.AsArray().Sum(o => o!["percent"]!.GetValue<double>()), 0);

        var inv = await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/inventory", new { itemKey = "chest-wooden", quantity = 2 }));
        Assert.Equal(2, Item(inv, "chest-wooden")["quantity"]!.GetValue<int>());
        var chest = Item(inv, "chest-wooden")["id"]!.GetValue<Guid>();
        var result = await Read(await u.PostAsync($"/api/me/inventory/{chest}/open", null));
        Assert.InRange(result["gold"]!.GetValue<long>(), 20, 60);
        Assert.Single(result["items"]!.AsArray());
        Assert.Equal(1, Item(result["inventory"]!, "chest-wooden")["quantity"]!.GetValue<int>());
        Assert.Equal(result["gold"]!.GetValue<long>(), result["inventory"]!["gold"]!.GetValue<long>());
    }

    [Fact]
    public async Task Enhancement_uses_stones_and_gold()
    {
        var (u, admin, id) = await RichHunterAsync("eco_enhance");
        await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/inventory", new { itemKey = "gear-wooden-sword", quantity = 1 }));
        var inv = await Read(await u.GetAsync("/api/me/inventory"));
        var sword = Item(inv, "gear-wooden-sword");
        Assert.Equal(100, sword["nextEnhance"]!["chance"]!.GetValue<double>());
        Assert.Equal("ENHANCE_STONES", await Code(await u.PostAsync($"/api/me/inventory/{sword["id"]}/enhance", null)));

        await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/inventory", new { itemKey = "mat-stone", quantity = 3 }));
        var result = await Read(await u.PostAsync($"/api/me/inventory/{sword["id"]}/enhance", null));
        Assert.True(result["success"]!.GetValue<bool>());
        Assert.Equal(1, result["level"]!.GetValue<int>());
        Assert.Equal(5000 - 50, result["inventory"]!["gold"]!.GetValue<long>());
        var after = Item(result["inventory"]!, "gear-wooden-sword");
        Assert.Equal(1, after["enhancement"]!.GetValue<int>());
        Assert.Equal(5.5, after["bonuses"]!["physicalDamage"]!.GetValue<double>());
        Assert.Equal(2, Item(result["inventory"]!, "mat-stone")["quantity"]!.GetValue<int>());
    }

    [Fact]
    public async Task Consumables_respect_the_active_effect_rules()
    {
        var (u, admin, id) = await RichHunterAsync("eco_potion");
        await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/inventory", new { itemKey = "potion-xp-small", quantity = 2 }));
        await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/inventory", new { itemKey = "potion-hp", quantity = 1 }));
        var inv = await Read(await admin.PostAsJsonAsync($"/api/admin/users/{id}/inventory", new { itemKey = "shield-streak", quantity = 1 }));
        var potion = Item(inv, "potion-xp-small")["id"]!.GetValue<Guid>();

        inv = await Read(await u.PostAsync($"/api/me/inventory/{potion}/use", null));
        var effect = Assert.Single(inv["effects"]!.AsArray());
        Assert.Equal("XpBoost", effect!["type"]!.GetValue<string>());
        Assert.Equal("EFFECT_ACTIVE", await Code(await u.PostAsync($"/api/me/inventory/{potion}/use", null)));
        Assert.Equal("ITEM_COMBAT_ONLY", await Code(await u.PostAsync($"/api/me/inventory/{Item(inv, "potion-hp")["id"]}/use", null)));

        inv = await Read(await u.PostAsync($"/api/me/inventory/{Item(inv, "shield-streak")["id"]}/use", null));
        Assert.Equal(2, inv["effects"]!.AsArray().Count);
    }

    [Fact]
    public async Task Companions_are_owned_once_and_follow_the_user()
    {
        var (u, _, _) = await RichHunterAsync("eco_pet");
        var inv = await Read(await u.PostAsJsonAsync("/api/market/offer-pet-slime/buy", new { count = 1 }));
        Assert.Equal("MARKET_OWNED", await Code(await u.PostAsJsonAsync("/api/market/offer-pet-slime/buy", new { count = 1 })));
        var pet = Item(inv, "pet-slime");
        Assert.Equal(1, pet["companionLevel"]!.GetValue<int>());
        inv = await Read(await u.PutAsJsonAsync("/api/me/inventory/companion", new { itemId = pet["id"]!.GetValue<Guid>() }));
        Assert.Equal("slime", inv["companion"]!["shape"]!.GetValue<string>());
        var character = await Read(await u.GetAsync("/api/me/character"));
        Assert.Equal("pet-slime", character["companion"]!["itemKey"]!.GetValue<string>());
    }

    [Fact]
    public async Task Admin_sees_the_economy_and_changes_are_audited()
    {
        var (u, admin, id) = await RichHunterAsync("eco_admin", gold: 1000, diamonds: 10);
        Assert.Equal(HttpStatusCode.Forbidden, (await u.GetAsync("/api/admin/economy/dashboard")).StatusCode);
        await Read(await u.PostAsJsonAsync("/api/market/offer-chest-wooden/buy", new { count = 2 }));

        var board = await Read(await admin.GetAsync("/api/admin/economy/dashboard"));
        Assert.True(board["goldInCirculation"]!.GetValue<long>() >= 400);
        Assert.Equal(14, board["days"]!.AsArray().Count);
        Assert.Contains(board["topItems"]!.AsArray(), t => t!["ref"]!.GetValue<string>() == "offer-chest-wooden" && t["count"]!.GetValue<int>() == 2);

        var balance = await Read(await admin.GetAsync("/api/admin/economy/balance"));
        balance["priceMultiplier"] = 2;
        await Read(await admin.PutAsJsonAsync("/api/admin/economy/balance", balance));
        var market = await Read(await u.GetAsync("/api/market"));
        Assert.Equal(600, market["offers"]!.AsArray().First(o => o!["key"]!.GetValue<string>() == "offer-chest-wooden")!["basePrice"]!["gold"]!.GetValue<long>());
        balance["priceMultiplier"] = 1;
        await Read(await admin.PutAsJsonAsync("/api/admin/economy/balance", balance));
        balance["sellRatio"] = 5;
        Assert.Equal("ECONOMY_INVALID", await Code(await admin.PutAsJsonAsync("/api/admin/economy/balance", balance)));

        var inv = await Read(await admin.GetAsync($"/api/admin/users/{id}/inventory"));
        var chest = Item(inv, "chest-wooden")["id"]!.GetValue<Guid>();
        inv = await Read(await admin.DeleteAsync($"/api/admin/users/{id}/inventory/{chest}"));
        Assert.DoesNotContain(inv["items"]!.AsArray(), i => i!["itemKey"]!.GetValue<string>() == "chest-wooden");
        var audit = await Read(await admin.GetAsync("/api/admin/audit-logs?action=economy.item-removed"));
        Assert.True(audit["items"]!.AsArray().Count >= 1);
    }
}
