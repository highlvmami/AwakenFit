using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AwakenFit.Tests.Api;

public sealed class ProgressionApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly AwakenFactory _factory;

    public ProgressionApiTests(AwakenFactory factory) => _factory = factory;

    private sealed record Sport(Guid Id, string Key, List<string> Muscles, double? MaxSpeedKmh);
    private sealed record Exercise(Guid Id, string Key);
    private sealed record Stat(string Code, int Total, int Training, int Allocated, double ProgressInto, double CostForNext);
    private sealed record Derived(string Key, double Value, bool Capped);
    private sealed record Progress(int Level, long TotalXp, long XpIntoLevel, long XpForNext, int FreePoints, int AcknowledgedLevel,
        long XpToday, long HeldXp, int HeldWorkouts, List<Stat> Stats, Dictionary<string, int> StatsMonthAgo, List<Derived> Derived);
    private sealed record RecordHit(string Type, double Value, double Previous);
    private sealed record Reward(bool Counted, string? HeldReason, long Xp, long XpBeforeCap, int BonusXp, Dictionary<string, double> StatProgress,
        List<RecordHit> Records, int LevelBefore, int LevelAfter, Dictionary<string, int> StatGains, int FreePoints);
    private sealed record Workout(Guid Id, string ReviewStatus, string? ReviewReason, Reward? Reward);
    private sealed record StatDetail(Stat Stat, List<JsonElement> EffectPerPoint, List<JsonElement> TopSources, List<JsonElement> History);
    private sealed record Body(Dictionary<string, double> Fatigue, Dictionary<string, double> WeeklyLoad, Dictionary<string, int> WeeklySets);
    private sealed record Profile(string UserName, string? Bio, List<Guid> FavoriteSportIds, string Visibility, bool HasAvatar, JsonElement Highlights);
    private sealed record TempPassword(string Password);
    private sealed record PersonalRecord(string Type, double Value);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<(Sport Gym, Sport Run, Dictionary<string, Exercise> Ex)> Catalog(HttpClient c)
    {
        var sports = await Read<List<Sport>>(await c.GetAsync("/api/sports"));
        var gym = sports.Single(s => s.Key == "fitness");
        var ex = await Read<List<Exercise>>(await c.GetAsync($"/api/exercises?sportId={gym.Id}"));
        return (gym, sports.Single(s => s.Key == "running"), ex.ToDictionary(e => e.Key));
    }

    private static object Bench(string clientId, Guid sportId, Guid benchId, double kg, int sets = 4, DateTimeOffset? at = null, bool warmup = false) => new
    {
        clientId, sportId, startedAt = at ?? DateTimeOffset.UtcNow.AddHours(-1), durationSeconds = 3600, warmupDone = warmup, cooldownDone = false,
        exercises = new[] { new { exerciseId = benchId, groupType = "None", sets = Enumerable.Range(0, sets)
            .Select(_ => new { reps = 8, weightKg = kg, isWarmup = false }).ToArray() } },
    };

    private static object RunBody(string clientId, Guid sportId, int minutes, double meters, DateTimeOffset? at = null) => new
    {
        clientId, sportId, startedAt = at ?? DateTimeOffset.UtcNow.AddHours(-3), durationSeconds = minutes * 60, intensity = "Moderate", distanceMeters = meters,
    };

    [Fact]
    public async Task Workout_grants_xp_stats_and_level_and_delete_takes_it_back()
    {
        var (c, _) = await _factory.RegisterAsync("xp_hunter");
        var (gym, _, ex) = await Catalog(c);
        var start = await Read<Progress>(await c.GetAsync("/api/me/progress"));
        Assert.Equal((1, 0L, 0), (start.Level, start.TotalXp, start.FreePoints));
        Assert.Equal(9, start.Stats.Count);
        Assert.Contains(start.Derived, d => d.Key == "maxHp" && d.Value == 105);

        var created = await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", Bench("xp-1", gym.Id, ex["bench-press"].Id, 60, warmup: true)));
        var reward = created.Reward!;
        Assert.True(reward.Counted);
        // 4 sets × (1 + 0.8 + 0.48) = 9.12 points → 45.6 ≈ 46 XP + 10 warm-up
        // (+10 more when the test runs at dawn or night local time, I12).
        Assert.Contains(reward.Xp, new long[] { 56, 66 });
        Assert.True(reward.StatProgress["STR"] > 0);
        Assert.True(reward.StatProgress["INT"] > 0);

        var p = await Read<Progress>(await c.GetAsync("/api/me/progress"));
        // Training XP is 56; completed daily quests (Stage 4) add their own XP on top.
        Assert.True(p.TotalXp >= reward.Xp);
        // The workout starts an hour ago: right after midnight it belongs to yesterday's cap.
        var sameDay = DateTimeOffset.UtcNow.AddHours(-1).Date == DateTimeOffset.UtcNow.Date;
        Assert.Equal(sameDay ? reward.Xp : 0, p.XpToday);

        // Enough work for a level up: three more sessions.
        Reward last = reward;
        for (var i = 0; i < 3; i++)
            last = (await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", Bench($"xp-{i + 2}", gym.Id, ex["back-squat"].Id, 80, 5)))).Reward!;
        p = await Read<Progress>(await c.GetAsync("/api/me/progress"));
        Assert.True(p.Level >= 2, $"level {p.Level} xp {p.TotalXp}");
        Assert.Equal((p.Level - 1) * 5, p.FreePoints);
        Assert.Equal(p.Level, last.LevelAfter);
        Assert.Equal(1, p.AcknowledgedLevel);

        await Read<Progress>(await c.PostAsJsonAsync("/api/me/progress/acknowledge-level", new { level = p.Level }));
        await c.DeleteAsync($"/api/workouts/{created.Id}");
        var after = await Read<Progress>(await c.GetAsync("/api/me/progress"));
        Assert.True(after.TotalXp < p.TotalXp);
        await Read<Workout>(await c.PostAsync($"/api/workouts/{created.Id}/restore", null));
        Assert.Equal(p.TotalXp, (await Read<Progress>(await c.GetAsync("/api/me/progress"))).TotalXp);
    }

    [Fact]
    public async Task Allocation_spends_free_points_and_feeds_derived_values()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (c, auth) = await _factory.RegisterAsync("allocator");
        await Read<Progress>(await admin.PutAsJsonAsync($"/api/admin/users/{auth.User.Id}/progress", new { totalXp = 383, reason = "test" }));
        var p = await Read<Progress>(await c.GetAsync("/api/me/progress"));
        Assert.Equal((3, 10), (p.Level, p.FreePoints));

        var bad = await c.PostAsJsonAsync("/api/me/progress/allocate", new { points = new { STR = 11 } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("ALLOCATION_NOT_ENOUGH", (await bad.Content.ReadFromJsonAsync<ErrorBody>())!.Code);

        p = await Read<Progress>(await c.PostAsJsonAsync("/api/me/progress/allocate", new { points = new { END = 4, AGI = 6 } }));
        Assert.Equal(0, p.FreePoints);
        Assert.Equal(4, p.Stats.Single(s => s.Code == "END").Allocated);
        Assert.Equal(100 + 40 + 15, p.Derived.Single(d => d.Key == "maxHp").Value);

        var detail = await Read<StatDetail>(await c.GetAsync("/api/me/progress/stats/agi"));
        Assert.Equal(6, detail.Stat.Total);
        Assert.NotEmpty(detail.EffectPerPoint);
        Assert.NotEmpty(detail.History);
    }

    [Fact]
    public async Task Personal_records_fatigue_and_body_status()
    {
        var (c, _) = await _factory.RegisterAsync("record_runner");
        var (_, run, _) = await Catalog(c);
        Assert.Equal(25, run.MaxSpeedKmh);
        Assert.Contains("quads", run.Muscles);

        var first = await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", RunBody("r1", run.Id, 30, 5000, DateTimeOffset.UtcNow.AddDays(-2))));
        Assert.Empty(first.Reward!.Records);
        var faster = await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", RunBody("r2", run.Id, 25, 5000)));
        Assert.Contains(faster.Reward!.Records, r => r.Type == "fastest-pace" && r.Value == 300);
        Assert.Equal(25, faster.Reward.BonusXp);

        var records = await Read<List<PersonalRecord>>(await c.GetAsync("/api/me/records"));
        Assert.Contains(records, r => r.Type == "fastest-pace" && r.Value == 300);
        var body = await Read<Body>(await c.GetAsync("/api/me/body"));
        Assert.True(body.Fatigue["quads"] > 0);
        Assert.True(body.WeeklyLoad["calves"] > 0);
    }

    [Fact]
    public async Task Impossible_speed_goes_to_review_and_earns_after_approval()
    {
        var (c, _) = await _factory.RegisterAsync("speedy_one");
        var (_, run, _) = await Catalog(c);
        var w = await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", RunBody("fast", run.Id, 30, 20000)));
        Assert.Equal("PendingReview", w.ReviewStatus);
        Assert.Equal("impossible-speed", w.ReviewReason);
        Assert.False(w.Reward!.Counted);
        var p = await Read<Progress>(await c.GetAsync("/api/me/progress"));
        Assert.Equal((0L, 1), (p.TotalXp, p.HeldWorkouts));

        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        (await admin.PostAsync($"/api/admin/reviews/{w.Id}/approve", null)).EnsureSuccessStatusCode();
        p = await Read<Progress>(await c.GetAsync("/api/me/progress"));
        Assert.True(p.TotalXp > 0);
        Assert.Equal(0, p.HeldWorkouts);
    }

    [Fact]
    public async Task Admin_edits_stats_and_resets_progress_with_audit()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (c, auth) = await _factory.RegisterAsync("edited_one");
        var p = await Read<Progress>(await admin.PutAsJsonAsync($"/api/admin/users/{auth.User.Id}/progress",
            new { trainingStats = new { STR = 12, LUK = 3 }, bonusPoints = 2, reason = "turnuva ödülü" }));
        Assert.Equal(12, p.Stats.Single(s => s.Code == "STR").Training);
        Assert.Equal(3, p.Stats.Single(s => s.Code == "LUK").Training);
        Assert.Equal(2, p.FreePoints);
        var audit = await admin.GetStringAsync("/api/admin/audit-logs?action=progress.adjusted");
        Assert.Contains(auth.User.Id.ToString(), audit);

        var reset = await Read<Progress>(await admin.PostAsync($"/api/admin/users/{auth.User.Id}/reset-progress", null));
        Assert.Equal((1, 0L, 0), (reset.Level, reset.TotalXp, reset.FreePoints));
        Assert.All(reset.Stats, s => Assert.Equal(0, s.Total));
        Assert.Contains("progress.reset", await admin.GetStringAsync("/api/admin/audit-logs?action=progress.reset"));

        var forbidden = await c.GetAsync($"/api/admin/users/{auth.User.Id}/progress");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task User_reset_needs_user_name_and_can_keep_or_delete_history()
    {
        var (c, _) = await _factory.RegisterAsync("resetter");
        var (gym, _, ex) = await Catalog(c);
        await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", Bench("rs-1", gym.Id, ex["bench-press"].Id, 50)));

        var wrong = await c.PostAsJsonAsync("/api/me/progress/reset", new { mode = "GameOnly", confirmUserName = "someone" });
        Assert.Equal("RESET_CONFIRM_MISMATCH", (await wrong.Content.ReadFromJsonAsync<ErrorBody>())!.Code);

        (await c.PostAsJsonAsync("/api/me/progress/reset", new { mode = "GameOnly", confirmUserName = "RESETTER" })).EnsureSuccessStatusCode();
        Assert.Equal(0, (await Read<Progress>(await c.GetAsync("/api/me/progress"))).TotalXp);
        Assert.Contains("rs-1", await c.GetStringAsync("/api/workouts"));

        (await c.PostAsJsonAsync("/api/me/progress/reset", new { mode = "Everything", confirmUserName = "resetter" })).EnsureSuccessStatusCode();
        Assert.DoesNotContain("rs-1", await c.GetStringAsync("/api/workouts"));
    }

    [Fact]
    public async Task Password_change_and_admin_temporary_password_flow()
    {
        var (c, auth) = await _factory.RegisterAsync("pw_changer", "Hunter123");
        var wrong = await c.PostAsJsonAsync("/api/me/password", new { currentPassword = "Nope12345", newPassword = "Hunter456" });
        Assert.Equal("PASSWORD_WRONG", (await wrong.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsJsonAsync("/api/me/password", new { currentPassword = "Hunter123", newPassword = "Hunter456" })).StatusCode);
        await _factory.SignInAsync("pw_changer", "Hunter456");

        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var temp = await Read<TempPassword>(await admin.PostAsync($"/api/admin/users/{auth.User.Id}/temporary-password", null));
        Assert.Equal(12, temp.Password.Length);
        Assert.DoesNotContain(temp.Password, await admin.GetStringAsync("/api/admin/audit-logs"));

        var (tc, _) = await _factory.SignInAsync("pw_changer", temp.Password);
        var blocked = await tc.GetAsync("/api/me/progress");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", (await blocked.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
        Assert.Equal(HttpStatusCode.NoContent,
            (await tc.PostAsJsonAsync("/api/me/password", new { currentPassword = temp.Password, newPassword = "Hunter789" })).StatusCode);
        var (fresh, _) = await _factory.SignInAsync("pw_changer", "Hunter789");
        (await fresh.GetAsync("/api/me/progress")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Profile_bio_favorites_and_game_balance_admin()
    {
        var (c, _) = await _factory.RegisterAsync("profile_owner");
        var (gym, run, ex) = await Catalog(c);
        var profile = await Read<Profile>(await c.PutAsJsonAsync("/api/me/profile",
            new { bio = "Sabah koşucusu", favoriteSportIds = new[] { gym.Id, run.Id }, visibility = "Public" }));
        Assert.Equal(("Sabah koşucusu", 2, "Public"), (profile.Bio, profile.FavoriteSportIds.Count, profile.Visibility));
        var tooLong = await c.PutAsJsonAsync("/api/me/profile", new { bio = new string('x', 201), visibility = "Public" });
        Assert.Equal("BIO_TOO_LONG", (await tooLong.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
        await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", Bench("pf-1", gym.Id, ex["bench-press"].Id, 40)));
        profile = await Read<Profile>(await c.GetAsync("/api/me/profile"));
        Assert.Equal(1, profile.Highlights.GetProperty("totalWorkouts").GetInt32());
        Assert.Equal(1, profile.Highlights.GetProperty("currentStreak").GetInt32());

        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var balance = await Read<JsonElement>(await admin.GetAsync("/api/admin/settings/game-balance"));
        Assert.Equal(1.5, balance.GetProperty("leveling").GetProperty("xpExponent").GetDouble());
        var invalid = await admin.PutAsJsonAsync("/api/admin/settings/game-balance", new { leveling = new { xpBase = 100, xpExponent = 9 } });
        Assert.Equal("BALANCE_INVALID", (await invalid.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/admin/settings/game-balance")).StatusCode);
    }
}
