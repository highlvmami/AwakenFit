using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwakenFit.Application.Competition;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AwakenFit.Tests.Api;

/// <summary>Stage 10 — guilds, raids, leaderboards and leagues, PvP, challenges, partners, halı saha tags and the world boss.</summary>
public sealed class CompetitionApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public CompetitionApiTests(AwakenFactory factory) => _factory = factory;

    // ------------------------------------------------------------------------------------------------ helpers

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return string.IsNullOrEmpty(body) ? new JsonObject() : JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code;

    private Task<(HttpClient Client, AuthBody Auth)> Admin() => _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);

    /// <summary>Gives a test user levels (and gold) through the admin panel.</summary>
    private static async Task PowerUp(HttpClient admin, Guid userId, long gold = 0)
    {
        await Read(await admin.PutAsJsonAsync($"/api/admin/users/{userId}/progress", new { totalXp = 60_000, reason = "test" }));
        if (gold > 0) await Read(await admin.PostAsJsonAsync($"/api/admin/users/{userId}/wallet", new { gold, diamonds = 0, reason = "test" }));
    }

    private async Task<(HttpClient A, Guid AId, HttpClient B, Guid BId)> FriendsAsync(string a, string b)
    {
        var (ca, aa) = await _factory.RegisterAsync(a);
        var (cb, ab) = await _factory.RegisterAsync(b);
        await Read(await ca.PostAsJsonAsync("/api/social/friends/requests", new { userName = b }));
        var incoming = (await Read(await cb.GetAsync("/api/social/friends")))["incoming"]!.AsArray();
        await Read(await cb.PostAsync($"/api/social/friends/requests/{incoming[0]!["id"]}/accept", null));
        return (ca, aa.User.Id, cb, ab.User.Id);
    }

    private static async Task<(Guid Gym, Guid Run, Guid Pitch, Dictionary<string, Guid> Exercises)> Catalog(HttpClient c)
    {
        var sports = (await Read(await c.GetAsync("/api/sports"))).AsArray();
        Guid Sport(string key) => sports.First(s => s!["key"]!.GetValue<string>() == key)!["id"]!.GetValue<Guid>();
        var gym = Sport("fitness");
        var ex = (await Read(await c.GetAsync($"/api/exercises?sportId={gym}"))).AsArray()
            .ToDictionary(e => e!["key"]!.GetValue<string>(), e => e!["id"]!.GetValue<Guid>());
        return (gym, Sport("running"), Sport("hali-saha"), ex);
    }

    private static object RunBody(string clientId, Guid sportId, DateTimeOffset at, int minutes = 30) => new
    {
        clientId, sportId, startedAt = at, durationSeconds = minutes * 60, intensity = "Moderate", distanceMeters = minutes * 160.0,
    };

    private static object PushUps(string clientId, Guid gym, Guid pushUp, DateTimeOffset at) => new
    {
        clientId, sportId = gym, startedAt = at, durationSeconds = 1200, warmupDone = false, cooldownDone = false,
        exercises = new[] { new { exerciseId = pushUp, groupType = "None", sets = new[] {
            new { reps = 20, isWarmup = false }, new { reps = 20, isWarmup = false }, new { reps = 20, isWarmup = false }, new { reps = 10, isWarmup = true } } } },
    };

    private static byte[] MakeJpeg(int seed)
    {
        var rnd = new Random(seed);
        using var img = new Image<Rgb24>(256, 192);
        for (var by = 0; by < 6; by++)
        for (var bx = 0; bx < 8; bx++)
        {
            var v = (byte)rnd.Next(256);
            for (var y = by * 32; y < by * 32 + 32; y++)
            for (var x = bx * 32; x < bx * 32 + 32; x++)
                img[x, y] = new Rgb24(v, (byte)(255 - v), (byte)rnd.Next(256));
        }
        using var ms = new MemoryStream();
        img.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    private static async Task<Guid> UploadPhoto(HttpClient c, int seed)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(MakeJpeg(seed));
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "photo.jpg");
        return (await Read(await c.PostAsync("/api/photos", form)))["id"]!.GetValue<Guid>();
    }

    private async Task<T> InScope<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider);
    }

    private Task<int> Grants(Guid userId, string kind) =>
        InScope(sp => sp.GetRequiredService<AppDbContext>().RewardGrants.CountAsync(g => g.UserId == userId && g.Kind == kind));

    // ------------------------------------------------------------------------------------------------ guilds (D2, L4)

    [Fact]
    public async Task Guild_can_be_founded_joined_trained_for_chatted_in_and_left()
    {
        var (admin, _) = await Admin();
        var (a, aAuth) = await _factory.RegisterAsync("gd_lead");
        var (b, bAuth) = await _factory.RegisterAsync("gd_member");
        var (stranger, _) = await _factory.RegisterAsync("gd_stranger");
        var body = new { name = "Gölge Avcıları", tag = "glg", description = "Akşam koşucuları", joinPolicy = "Open", minLevel = 1 };

        Assert.Equal("GUILD_LEVEL_LOW", await Code(await a.PostAsJsonAsync("/api/guilds", body)));
        await PowerUp(admin, aAuth.User.Id, gold: 600);
        var goldBefore = (await Read(await a.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>();
        var created = await Read(await a.PostAsJsonAsync("/api/guilds", body));
        var guildId = created["guild"]!["id"]!.GetValue<Guid>();
        Assert.Equal("Leader", created["myRole"]!.GetValue<string>());
        Assert.Equal("GLG", created["guild"]!["tag"]!.GetValue<string>());
        // Founding cost 500 gold.
        Assert.Equal(goldBefore - 500, (await Read(await a.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>());

        // Names are unique regardless of case.
        await PowerUp(admin, bAuth.User.Id);
        Assert.Equal("GUILD_NAME_TAKEN", await Code(await b.PostAsJsonAsync("/api/guilds", body with { name = "gölge AVCILARI" })));

        // Open guild: joins at once, and the guild room opens.
        var mine = await Read(await b.PostAsync($"/api/guilds/{guildId}/join", null));
        Assert.Equal("Member", mine["guild"]!["myRole"]!.GetValue<string>());
        Assert.Equal(2, mine["guild"]!["members"]!.AsArray().Count);
        Assert.Contains((await Read(await b.GetAsync("/api/guilds?q=gölge"))).AsArray(), g => g!["id"]!.GetValue<Guid>() == guildId);

        // B trains: the guild's XP and the weekly quest move.
        var (_, run, _, _) = await Catalog(b);
        await Read(await b.PostAsJsonAsync("/api/workouts", RunBody("gd-1", run, DateTimeOffset.UtcNow)));
        var detail = await Read(await a.GetAsync($"/api/guilds/{guildId}"));
        var member = detail["members"]!.AsArray().First(m => m!["user"]!["id"]!.GetValue<Guid>() == bAuth.User.Id)!;
        Assert.True(member["contributedXp"]!.GetValue<long>() > 0);
        Assert.True(member["weekXp"]!.GetValue<long>() > 0);
        var total = detail["guild"]!["totalXp"]!.GetValue<long>();
        Assert.Equal(member["contributedXp"]!.GetValue<long>(), total);
        var quest = detail["quests"]!.AsArray().First(q => q!["key"]!.GetValue<string>() == "guild-workouts")!;
        Assert.Equal(1, quest["progress"]!.GetValue<double>());
        Assert.Equal(6, quest["target"]!.GetValue<double>()); // 3 per member

        // L4 — guild room: only members read it, only the leader or an officer pins.
        var msg = await Read(await a.PostAsJsonAsync($"/api/guilds/{guildId}/chat", new { text = "Raid bu akşam 20:00" }));
        var chat = await Read(await b.GetAsync($"/api/guilds/{guildId}/chat"));
        Assert.Single(chat["items"]!.AsArray());
        Assert.Equal("gd_lead", chat["names"]![aAuth.User.Id.ToString()]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Forbidden, (await b.PutAsJsonAsync($"/api/guilds/{guildId}/chat/pin", new { messageId = msg["id"] })).StatusCode);
        var pinned = await Read(await a.PutAsJsonAsync($"/api/guilds/{guildId}/chat/pin", new { messageId = msg["id"] }));
        Assert.Equal(msg["id"]!.GetValue<Guid>(), pinned["pinned"]!["id"]!.GetValue<Guid>());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/guilds/{guildId}/chat")).StatusCode);
        // The room is encrypted like private chat.
        await InScope(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var row = await db.ChatMessages.AsNoTracking().SingleAsync(m => m.Id == msg["id"]!.GetValue<Guid>());
            Assert.DoesNotContain("Raid", System.Text.Encoding.UTF8.GetString(row.Cipher));
            return 0;
        });

        // Roles: the leader promotes; officers cannot remove officers.
        var promoted = await Read(await a.PutAsJsonAsync($"/api/guilds/{guildId}/members/{bAuth.User.Id}/role", new { role = "Officer" }));
        Assert.Contains(promoted["members"]!.AsArray(), m => m!["role"]!.GetValue<string>() == "Officer");
        Assert.Equal(HttpStatusCode.Forbidden, (await b.DeleteAsync($"/api/guilds/{guildId}/members/{aAuth.User.Id}")).StatusCode);

        // B leaves: the guild keeps the XP B earned, and B waits before joining another guild.
        var left = await Read(await b.PostAsync("/api/guilds/leave", null));
        Assert.Null(left["guild"]);
        Assert.NotNull(left["canJoinAt"]);
        var after = await Read(await a.GetAsync($"/api/guilds/{guildId}"));
        Assert.Equal(total, after["guild"]!["totalXp"]!.GetValue<long>());
        Assert.Single(after["members"]!.AsArray());
        Assert.Equal("GUILD_COOLDOWN", await Code(await b.PostAsync($"/api/guilds/{guildId}/join", null)));
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/guilds/{guildId}/chat")).StatusCode);
    }

    [Fact]
    public async Task Request_guilds_review_join_requests()
    {
        var (admin, _) = await Admin();
        var (lead, leadAuth) = await _factory.RegisterAsync("gr_lead");
        var (applicant, applicantAuth) = await _factory.RegisterAsync("gr_applicant");
        await PowerUp(admin, leadAuth.User.Id, gold: 500);
        var g = await Read(await lead.PostAsJsonAsync("/api/guilds", new { name = "Sabahçılar", tag = "SBH", joinPolicy = "Request" }));
        var guildId = g["guild"]!["id"]!.GetValue<Guid>();

        var waiting = await Read(await applicant.PostAsync($"/api/guilds/{guildId}/join", null));
        Assert.Null(waiting["guild"]);
        Assert.Contains(waiting["pendingRequestGuildIds"]!.AsArray(), x => x!.GetValue<Guid>() == guildId);
        Assert.Equal("GUILD_REQUEST_PENDING", await Code(await applicant.PostAsync($"/api/guilds/{guildId}/join", null)));
        var notes = await Read(await lead.GetAsync("/api/notifications"));
        Assert.Contains(notes["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "guild");

        var detail = await Read(await lead.GetAsync($"/api/guilds/{guildId}"));
        var request = detail["requests"]!.AsArray().Single()!;
        Assert.Equal(applicantAuth.User.Id, request["user"]!["id"]!.GetValue<Guid>());
        var accepted = await Read(await lead.PostAsync($"/api/guilds/{guildId}/requests/{request["id"]}/accept", null));
        Assert.Equal(2, accepted["members"]!.AsArray().Count);
        Assert.Empty(accepted["requests"]!.AsArray());

        // Admin moderation: rename, then disband.
        var renamed = await Read(await admin.PutAsJsonAsync($"/api/admin/competition/guilds/{guildId}", new { name = "Erkenciler", tag = "ERK" }));
        Assert.Equal("Erkenciler", renamed["guild"]!["name"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Forbidden, (await applicant.GetAsync("/api/admin/competition/guilds")).StatusCode);
        await Read(await admin.DeleteAsync($"/api/admin/competition/guilds/{guildId}"));
        Assert.Null((await Read(await applicant.GetAsync("/api/guilds/mine")))["guild"]);
    }

    // ------------------------------------------------------------------------------------------------ raids (D5)

    [Fact]
    public async Task Raid_takes_damage_from_workouts_and_pays_contributors_when_the_boss_falls()
    {
        var (admin, _) = await Admin();
        var settings = await Read(await admin.GetAsync("/api/admin/competition/settings"));
        settings["raid"]!["bosses"]![0]!["hpPerMember"] = 5;
        await Read(await admin.PutAsJsonAsync("/api/admin/competition/settings", settings));

        var (lead, leadAuth) = await _factory.RegisterAsync("rd_lead");
        var (fighter, fighterAuth) = await _factory.RegisterAsync("rd_fighter");
        await PowerUp(admin, leadAuth.User.Id, gold: 500);
        var g = await Read(await lead.PostAsJsonAsync("/api/guilds", new { name = "Raid Ekibi", tag = "RAID", joinPolicy = "Open" }));
        var guildId = g["guild"]!["id"]!.GetValue<Guid>();
        await Read(await fighter.PostAsync($"/api/guilds/{guildId}/join", null));

        Assert.Equal(HttpStatusCode.Forbidden, (await fighter.PostAsJsonAsync($"/api/guilds/{guildId}/raids", new { bossKey = "raid-stone-golem" })).StatusCode);
        Assert.Equal("RAID_LOCKED", await Code(await lead.PostAsJsonAsync($"/api/guilds/{guildId}/raids", new { bossKey = "raid-shadow-monarch" })));
        var started = await Read(await lead.PostAsJsonAsync($"/api/guilds/{guildId}/raids", new { bossKey = "raid-stone-golem" }));
        Assert.Equal(10, started["raid"]!["maxHp"]!.GetValue<double>());
        Assert.Contains((await Read(await fighter.GetAsync("/api/notifications")))["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "raid");

        var (_, run, _, _) = await Catalog(fighter);
        await Read(await fighter.PostAsJsonAsync("/api/workouts", RunBody("rd-1", run, DateTimeOffset.UtcNow)));
        var after = await Read(await lead.GetAsync($"/api/guilds/{guildId}"));
        Assert.Null(after["raid"]);
        var past = after["pastRaids"]!.AsArray()[0]!;
        Assert.Equal("Defeated", past["status"]!.GetValue<string>());
        Assert.Equal(fighterAuth.User.Id, past["contributors"]![0]!["user"]!["id"]!.GetValue<Guid>());
        Assert.Equal(1, await Grants(fighterAuth.User.Id, "raid"));
        Assert.Equal(0, await Grants(leadAuth.User.Id, "raid")); // no damage, no reward
        Assert.Equal("RAID_COOLDOWN", await Code(await lead.PostAsJsonAsync($"/api/guilds/{guildId}/raids", new { bossKey = "raid-stone-golem" })));
    }

    // ------------------------------------------------------------------------------------------------ leaderboards and leagues (D3, L6)

    [Fact]
    public async Task Boards_rank_counted_workouts_by_scope_and_league()
    {
        var (admin, _) = await Admin();
        var city = await Read(await admin.PostAsJsonAsync("/api/admin/competition/leagues", new { kind = "City", name = "Ankara" }));
        var school = await Read(await admin.PostAsJsonAsync("/api/admin/competition/leagues",
            new { kind = "School", name = "ODTÜ", cityId = city["id"]!.GetValue<Guid>() }));
        Assert.Equal("LEAGUE_EXISTS", await Code(await admin.PostAsJsonAsync("/api/admin/competition/leagues", new { kind = "City", name = "ankara" })));

        var (u, auth) = await _factory.RegisterAsync("lb_runner");
        var options = await Read(await u.GetAsync("/api/leagues"));
        Assert.Contains(options["schools"]!.AsArray(), s => s!["name"]!.GetValue<string>() == "ODTÜ");
        var mine = await Read(await u.PutAsJsonAsync("/api/leagues/mine", new { schoolId = school["id"], cityId = city["id"] }));
        Assert.Equal("ODTÜ", mine["school"]!["name"]!.GetValue<string>());
        Assert.Equal("LEAGUE_INVALID", await Code(await u.PutAsJsonAsync("/api/leagues/mine", new { schoolId = city["id"] })));

        var (gym, run, _, ex) = await Catalog(u);
        await Read(await u.PostAsJsonAsync("/api/workouts", PushUps("lb-1", gym, ex["push-up"], DateTimeOffset.UtcNow.AddHours(-2))));
        await Read(await u.PostAsJsonAsync("/api/workouts", RunBody("lb-2", run, DateTimeOffset.UtcNow.AddMinutes(-40))));

        var pushUps = await Read(await u.GetAsync("/api/leaderboards?category=PushUps&period=Week"));
        var row = pushUps["rows"]!.AsArray().First(r => r!["user"]!["id"]!.GetValue<Guid>() == auth.User.Id)!;
        Assert.Equal(60, row["value"]!.GetValue<double>()); // warm-up set left out
        Assert.Equal(auth.User.Id, pushUps["me"]!["user"]!["id"]!.GetValue<Guid>());

        var km = await Read(await u.GetAsync("/api/leaderboards?category=DistanceKm&period=Month&scope=City"));
        Assert.Equal("Ankara", km["leagueName"]!.GetValue<string>());
        Assert.Equal(4.8, km["me"]!["value"]!.GetValue<double>());

        var bySchool = await Read(await u.GetAsync("/api/leaderboards?category=Xp&period=AllTime&scope=School"));
        Assert.Equal(1, bySchool["participants"]!.GetValue<int>());
        Assert.Equal(1, bySchool["me"]!["rank"]!.GetValue<int>());

        var friends = await Read(await u.GetAsync("/api/leaderboards?category=Xp&scope=Friends"));
        Assert.Single(friends["rows"]!.AsArray());
    }

    // ------------------------------------------------------------------------------------------------ PvP (D4)

    [Fact]
    public async Task Duel_changes_both_ratings_and_the_defender_can_watch_it()
    {
        var (admin, _) = await Admin();
        var (a, aAuth) = await _factory.RegisterAsync("pv_attacker");
        var (b, bAuth) = await _factory.RegisterAsync("pv_defender");
        var (low, _) = await _factory.RegisterAsync("pv_rookie");
        Assert.Equal("PVP_LEVEL_LOW", await Code(await low.PostAsJsonAsync("/api/pvp/duel", new { userId = bAuth.User.Id })));
        await PowerUp(admin, aAuth.User.Id);
        await PowerUp(admin, bAuth.User.Id);

        var overview = await Read(await a.GetAsync("/api/pvp"));
        Assert.Equal(1000, overview["me"]!["rating"]!.GetValue<int>());
        Assert.True(overview["me"]!["eligible"]!.GetValue<bool>());
        Assert.NotEmpty(overview["suggestions"]!.AsArray());

        var duel = await Read(await a.PostAsJsonAsync("/api/pvp/duel", new { userId = bAuth.User.Id }));
        Assert.Equal("pvp", duel["battle"]!["kind"]!.GetValue<string>());
        var mineAfter = duel["me"]!["rating"]!.GetValue<int>();
        var theirs = await Read(await b.GetAsync("/api/pvp"));
        Assert.Equal(2000, mineAfter + theirs["me"]!["rating"]!.GetValue<int>()); // Elo is zero-sum
        Assert.Equal(4, duel["me"]!["attacksLeft"]!.GetValue<int>());
        var defended = theirs["history"]!.AsArray().Single()!;
        Assert.False(defended["attacking"]!.GetValue<bool>());
        Assert.Contains((await Read(await b.GetAsync("/api/notifications")))["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "pvp");

        var battleId = duel["match"]!["battleId"]!.GetValue<Guid>();
        await Read(await b.GetAsync($"/api/combat/battles/{battleId}"));
        Assert.Equal(HttpStatusCode.NotFound, (await low.GetAsync($"/api/combat/battles/{battleId}")).StatusCode);
        Assert.Equal("PVP_SAME_OPPONENT", await Code(await a.PostAsJsonAsync("/api/pvp/duel", new { userId = bAuth.User.Id })));
        Assert.Equal("PVP_SELF", await Code(await a.PostAsJsonAsync("/api/pvp/duel", new { userId = aAuth.User.Id })));

        var board = await Read(await a.GetAsync("/api/leaderboards?category=Pvp"));
        Assert.Contains(board["rows"]!.AsArray(), r => r!["user"]!["id"]!.GetValue<Guid>() == aAuth.User.Id && r["tierKey"] is not null);
    }

    // ------------------------------------------------------------------------------------------------ challenges (D7)

    [Fact]
    public async Task Challenge_between_friends_is_scored_from_workouts_and_pays_the_winner()
    {
        var (a, aId, b, bId) = await FriendsAsync("ch_alpha", "ch_bravo");
        var (stranger, strangerAuth) = await _factory.RegisterAsync("ch_stranger");
        Assert.Equal(HttpStatusCode.Forbidden, (await a.PostAsJsonAsync("/api/challenges",
            new { userId = strangerAuth.User.Id, metric = "Workouts", durationDays = 1 })).StatusCode);
        Assert.Equal("CHALLENGE_INVALID", await Code(await a.PostAsJsonAsync("/api/challenges", new { userId = bId, metric = "Workouts", durationDays = 2 })));

        var created = await Read(await a.PostAsJsonAsync("/api/challenges", new { userId = bId, metric = "Workouts", durationDays = 1, message = "Hadi bakalım!" }));
        Assert.Equal("Pending", created["status"]!.GetValue<string>());
        Assert.Equal("CHALLENGE_PENDING", await Code(await b.PostAsJsonAsync("/api/challenges", new { userId = aId, metric = "Xp", durationDays = 1 })));
        var incoming = await Read(await b.GetAsync("/api/challenges"));
        var id = incoming["incoming"]!.AsArray().Single()!["id"]!.GetValue<Guid>();
        Assert.Equal("CHALLENGE_NOT_OPPONENT", await Code(await a.PostAsync($"/api/challenges/{id}/accept", null)));
        var accepted = await Read(await b.PostAsync($"/api/challenges/{id}/accept", null));
        Assert.Equal("Active", accepted["status"]!.GetValue<string>());

        var (_, run, _, _) = await Catalog(b);
        await Read(await b.PostAsJsonAsync("/api/workouts", RunBody("ch-1", run, DateTimeOffset.UtcNow)));
        var live = await Read(await b.GetAsync("/api/challenges"));
        Assert.Equal(1, live["active"]![0]!["myScore"]!.GetValue<double>());
        Assert.Equal(0, live["active"]![0]!["theirScore"]!.GetValue<double>());

        // Time runs out: the background job closes the challenge and pays the winner.
        await InScope(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var c = await db.Challenges.SingleAsync(x => x.Id == id);
            db.Entry(c).Property(nameof(AwakenFit.Domain.Competition.Challenge.EndsAt)).CurrentValue = DateTimeOffset.UtcNow; // B trained before this moment
            await db.SaveChangesAsync();
            return await sp.GetRequiredService<ICompetitionTracker>().RunDueAsync();
        });
        var done = await Read(await a.GetAsync("/api/challenges"));
        var finished = done["finished"]!.AsArray().Single()!;
        Assert.Equal("Completed", finished["status"]!.GetValue<string>());
        Assert.Equal(bId, finished["winnerId"]!.GetValue<Guid>());
        Assert.Equal(1, await Grants(bId, "challenge"));
        Assert.Equal(0, await Grants(aId, "challenge")); // scored zero: nothing for showing up
    }

    // ------------------------------------------------------------------------------------------------ partners (H5)

    [Fact]
    public async Task Friends_training_at_the_same_time_both_get_the_partner_bonus_once()
    {
        var (a, aId, b, bId) = await FriendsAsync("pt_alpha", "pt_bravo");
        var (_, run, _, _) = await Catalog(a);
        var at = DateTimeOffset.UtcNow.AddMinutes(-45);
        await Read(await a.PostAsJsonAsync("/api/workouts", RunBody("pt-a", run, at)));
        await Read(await b.PostAsJsonAsync("/api/workouts", RunBody("pt-b", run, at.AddMinutes(5))));
        Assert.Equal(1, await Grants(aId, "partner"));
        Assert.Equal(1, await Grants(bId, "partner"));
        Assert.Contains((await Read(await a.GetAsync("/api/notifications")))["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "partner");

        // Editing a workout does not pay the same pair twice.
        var list = await Read(await b.GetAsync("/api/workouts"));
        var workoutId = list["items"]![0]!["id"]!.GetValue<Guid>();
        await Read(await b.PutAsJsonAsync($"/api/workouts/{workoutId}", RunBody("pt-b", run, at.AddMinutes(5), 31)));
        Assert.Equal(1, await Grants(bId, "partner"));
    }

    // ------------------------------------------------------------------------------------------------ halı saha tags

    [Fact]
    public async Task Tagged_friend_gets_the_match_and_both_get_the_team_bonus()
    {
        var (a, aId, b, bId) = await FriendsAsync("tg_owner", "tg_friend");
        var (stranger, strangerAuth) = await _factory.RegisterAsync("tg_stranger");
        var (_, _, pitch, _) = await Catalog(a);
        var photo = await UploadPhoto(a, 77);
        var match = await Read(await a.PostAsJsonAsync("/api/workouts", new
        {
            clientId = "tg-1", sportId = pitch, startedAt = DateTimeOffset.UtcNow.AddMinutes(-100), durationSeconds = 5400, intensity = "Hard", photoId = photo,
        }));
        var matchId = match["id"]!.GetValue<Guid>();

        Assert.True((await Read(await a.GetAsync($"/api/workouts/{matchId}/tags")))["canTag"]!.GetValue<bool>());
        Assert.Equal("TAG_NOT_FRIENDS", await Code(await a.PostAsJsonAsync($"/api/workouts/{matchId}/tags", new { userIds = new[] { strangerAuth.User.Id } })));
        var tagged = await Read(await a.PostAsJsonAsync($"/api/workouts/{matchId}/tags", new { userIds = new[] { bId } }));
        Assert.Equal("Pending", tagged["tags"]![0]!["status"]!.GetValue<string>());

        // The tagged friend sees the photo; strangers do not.
        Assert.Equal(HttpStatusCode.OK, (await b.GetAsync($"/api/photos/{photo}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/photos/{photo}")).StatusCode);

        var incoming = await Read(await b.GetAsync("/api/tags/incoming"));
        var tagId = incoming.AsArray().Single()!["id"]!.GetValue<Guid>();
        var accepted = await Read(await b.PostAsync($"/api/tags/{tagId}/accept", null));
        Assert.Equal("Accepted", accepted["status"]!.GetValue<string>());
        Assert.Equal("TAG_CLOSED", await Code(await b.PostAsync($"/api/tags/{tagId}/accept", null)));

        var mine = await Read(await b.GetAsync("/api/workouts"));
        var copy = mine["items"]!.AsArray().Single()!;
        Assert.Equal(matchId, copy["taggedFromWorkoutId"]!.GetValue<Guid>());
        Assert.Equal(5400, copy["durationSeconds"]!.GetValue<int>());
        Assert.Equal("TAG_COPY_READONLY", await Code(await b.PutAsJsonAsync($"/api/workouts/{copy["id"]}", new
        {
            clientId = "tag-edit", sportId = pitch, startedAt = DateTimeOffset.UtcNow.AddMinutes(-100), durationSeconds = 9000, intensity = "Hard", photoId = photo,
        })));
        Assert.Equal(1, await Grants(aId, "team"));
        Assert.Equal(1, await Grants(bId, "team"));
        Assert.False((await Read(await b.GetAsync($"/api/workouts/{copy["id"]}/tags")))["canTag"]!.GetValue<bool>());
    }

    // ------------------------------------------------------------------------------------------------ world boss (J7) and admin

    [Fact]
    public async Task World_boss_counts_everyones_workouts_and_rewards_participants()
    {
        var (admin, _) = await Admin();
        var (u, auth) = await _factory.RegisterAsync("wb_hunter");
        Assert.Equal(HttpStatusCode.Forbidden, (await u.PostAsJsonAsync("/api/admin/competition/world-bosses",
            new { name = new { tr = "Titan" }, maxHp = 1000, endsAt = DateTimeOffset.UtcNow.AddDays(1) })).StatusCode);
        var boss = await Read(await admin.PostAsJsonAsync("/api/admin/competition/world-bosses", new
        {
            name = new { tr = "Kızıl Titan", en = "Crimson Titan" }, description = new { tr = "Herkes birlikte." }, icon = "🌋", maxHp = 1_000_000,
            endsAt = DateTimeOffset.UtcNow.AddDays(1),
        }));
        var bossId = boss["id"]!.GetValue<Guid>();
        Assert.Equal("WORLD_BOSS_OVERLAP", await Code(await admin.PostAsJsonAsync("/api/admin/competition/world-bosses",
            new { name = new { tr = "İkinci" }, maxHp = 1000, endsAt = DateTimeOffset.UtcNow.AddHours(5) })));
        Assert.Contains((await Read(await u.GetAsync("/api/notifications")))["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "world-boss");

        var (_, run, _, _) = await Catalog(u);
        await Read(await u.PostAsJsonAsync("/api/workouts", RunBody("wb-1", run, DateTimeOffset.UtcNow)));
        var current = await Read(await u.GetAsync("/api/world-boss"));
        Assert.Equal(bossId, current["id"]!.GetValue<Guid>());
        Assert.True(current["myDamage"]!.GetValue<double>() > 0);
        Assert.Equal(1, current["myRank"]!.GetValue<int>());
        Assert.Equal(current["damage"]!.GetValue<double>(), current["myDamage"]!.GetValue<double>());

        var cancelled = await Read(await admin.PostAsync($"/api/admin/competition/world-bosses/{bossId}/cancel", null));
        Assert.Equal("Expired", cancelled["status"]!.GetValue<string>());
        Assert.True(await Grants(auth.User.Id, "world-boss") >= 2); // participation + top damage
        var dash = await Read(await admin.GetAsync("/api/admin/competition/dashboard"));
        Assert.True(dash["guilds"]!.GetValue<int>() >= 0);
    }

    [Fact]
    public async Task Competition_settings_are_validated_and_admin_only()
    {
        var (admin, _) = await Admin();
        var (u, auth) = await _factory.RegisterAsync("cs_user");
        Assert.Equal(HttpStatusCode.Forbidden, (await u.GetAsync("/api/admin/competition/settings")).StatusCode);
        var settings = await Read(await admin.GetAsync("/api/admin/competition/settings"));
        settings["pvp"]!["kFactor"] = 0;
        Assert.Equal("COMPETITION_INVALID", await Code(await admin.PutAsJsonAsync("/api/admin/competition/settings", settings)));

        var pvp = await Read(await admin.PutAsJsonAsync($"/api/admin/competition/pvp/{auth.User.Id}", new { rating = 1300 }));
        Assert.Equal(("gold", 1300), (pvp["tier"]!.GetValue<string>(), pvp["rating"]!.GetValue<int>()));
    }
}
