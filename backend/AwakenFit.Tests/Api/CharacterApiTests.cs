using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AwakenFit.Tests.Api;

public sealed class CharacterApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public CharacterApiTests(AwakenFactory factory) => _factory = factory;

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code;

    [Fact]
    public async Task New_hunter_gets_a_default_character_and_can_change_it()
    {
        var (c, _) = await _factory.RegisterAsync("char_hunter");
        var me = await Read(await c.GetAsync("/api/me/character"));
        var appearance = me["appearance"]!;
        Assert.Equal("hair-short", appearance["parts"]!["hair"]!.GetValue<string>());
        Assert.Equal("torso-tshirt", appearance["parts"]!["torso"]!.GetValue<string>());
        Assert.Equal(3, me["lookSlots"]!.GetValue<int>());
        Assert.Equal("E", me["visual"]!["rank"]!.GetValue<string>());
        var parts = me["parts"]!.AsArray();
        Assert.Contains(parts, p => p!["key"]!.GetValue<string>() == "hair-mohawk" && !p["unlocked"]!.GetValue<bool>());

        appearance["parts"]!["hair"] = "hair-spiky";
        appearance["hairColor"] = "#ff0044";
        appearance["accessories"] = new JsonArray("acc-watch");
        var saved = await Read(await c.PutAsJsonAsync("/api/me/character", appearance));
        Assert.Equal("hair-spiky", saved["appearance"]!["parts"]!["hair"]!.GetValue<string>());
        Assert.Equal("#ff0044", saved["appearance"]!["hairColor"]!.GetValue<string>());

        appearance["parts"]!["hair"] = "hair-mohawk";
        var locked = await c.PutAsJsonAsync("/api/me/character", appearance);
        Assert.Equal(HttpStatusCode.BadRequest, locked.StatusCode);
        Assert.Equal("PART_LOCKED", await Code(locked));

        appearance["parts"]!["hair"] = "torso-tank";
        Assert.Equal("PART_UNKNOWN", await Code(await c.PutAsJsonAsync("/api/me/character", appearance)));
    }

    [Fact]
    public async Task Looks_can_be_saved_and_applied()
    {
        var (c, _) = await _factory.RegisterAsync("char_looks");
        var appearance = (await Read(await c.GetAsync("/api/me/character")))["appearance"]!;
        await Read(await c.PutAsJsonAsync("/api/me/character/looks/1", new { name = "Spor salonu" }));

        appearance["parts"]!["torso"] = "torso-tank";
        await Read(await c.PutAsJsonAsync("/api/me/character", appearance));
        var applied = await Read(await c.PostAsync("/api/me/character/looks/1/apply", null));
        Assert.Equal("torso-tshirt", applied["appearance"]!["parts"]!["torso"]!.GetValue<string>());
        Assert.Single(applied["looks"]!.AsArray());

        Assert.Equal("LOOK_SLOT", await Code(await c.PutAsJsonAsync("/api/me/character/looks/4", new { name = "x" })));
        var deleted = await Read(await c.DeleteAsync("/api/me/character/looks/1"));
        Assert.Empty(deleted["looks"]!.AsArray());
    }

    [Fact]
    public async Task Showcase_respects_profile_visibility()
    {
        var (owner, _) = await _factory.RegisterAsync("char_show");
        var (other, _) = await _factory.RegisterAsync("char_viewer");
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync("/api/characters/char_show")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/characters/char_show")).StatusCode);

        var profile = await Read(await owner.GetAsync("/api/me/profile"));
        await Read(await owner.PutAsJsonAsync("/api/me/profile", new
        {
            bio = (string?)null, favoriteSportIds = Array.Empty<Guid>(), visibility = "Public",
        }));
        var show = await Read(await other.GetAsync("/api/characters/char_show"));
        Assert.Equal("char_show", show["userName"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/characters/nobody_here")).StatusCode);
        Assert.NotNull(profile);
    }

    [Fact]
    public async Task Admin_tunes_visuals_and_resets_a_character()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (u, auth) = await _factory.RegisterAsync("char_admin_target");
        var appearance = (await Read(await u.GetAsync("/api/me/character")))["appearance"]!;
        appearance["skinColor"] = "#123456";
        await Read(await u.PutAsJsonAsync("/api/me/character", appearance));

        Assert.Equal(HttpStatusCode.Forbidden, (await u.GetAsync("/api/admin/settings/character-visuals")).StatusCode);
        var settings = await Read(await admin.GetAsync("/api/admin/settings/character-visuals"));
        var original = settings.DeepClone();
        try
        {
            settings["lookSlots"] = 5;
            await Read(await admin.PutAsJsonAsync("/api/admin/settings/character-visuals", settings));
            Assert.Equal(5, (await Read(await u.GetAsync("/api/me/character")))["lookSlots"]!.GetValue<int>());
            settings["lookSlots"] = 1;
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/settings/character-visuals", settings)).StatusCode);
        }
        finally
        {
            await admin.PutAsJsonAsync("/api/admin/settings/character-visuals", original);
        }

        Assert.Equal("#123456", (await Read(await admin.GetAsync($"/api/admin/users/{auth.User.Id}/character")))["appearance"]!["skinColor"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{auth.User.Id}/character/reset", null)).StatusCode);
        Assert.NotEqual("#123456", (await Read(await u.GetAsync("/api/me/character")))["appearance"]!["skinColor"]!.GetValue<string>());
    }
}
