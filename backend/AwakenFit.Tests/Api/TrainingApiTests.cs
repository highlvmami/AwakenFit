using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AwakenFit.Tests.Api;

public sealed class TrainingApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly AwakenFactory _factory;

    public TrainingApiTests(AwakenFactory factory) => _factory = factory;

    private sealed record Loc(string Tr, string? En);
    private sealed record Sport(Guid Id, string Key, Loc Name, string LoggingMode, bool RequiresPhoto);
    private sealed record Exercise(Guid Id, string Key, string Tracking, Dictionary<string, double> StatWeights);
    private sealed record SetBody(int? Reps, double? WeightKg, int? DurationSeconds, double? DistanceMeters, int? Rpe, bool IsWarmup);
    private sealed record ExBody(Guid ExerciseId, string? GroupKey, string GroupType, string? Notes, List<SetBody> Sets);
    private sealed record Workout(Guid Id, string ClientId, Guid SportId, string ReviewStatus, string? ReviewReason, double VolumeKg, List<ExBody> Exercises);
    private sealed record History(string? LastNote, List<SetBody> LastSets, double BestE1rm, List<JsonElement> Sessions);
    private sealed record Photo(Guid Id, int Width, int Height, bool LooksLikeEarlierPhoto);
    private sealed record Paged<T>(List<T> Items, int TotalCount);
    private sealed record Review(Guid WorkoutId, string UserName, string Status, string? Reason);
    private sealed record Template(Guid Id, bool IsBuiltIn, string? ProgramKey, int DayOrder, List<JsonElement> Items);

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<(Sport Gym, Sport Pitch, Sport Run, List<Exercise> Exercises)> Catalog(HttpClient c)
    {
        var sports = await Read<List<Sport>>(await c.GetAsync("/api/sports"));
        var gym = sports.Single(s => s.Key == "fitness");
        var exercises = await Read<List<Exercise>>(await c.GetAsync($"/api/exercises?sportId={gym.Id}"));
        return (gym, sports.Single(s => s.Key == "hali-saha"), sports.Single(s => s.Key == "running"), exercises);
    }

    private static object StrengthBody(string clientId, Guid sportId, Guid benchId, double weight, string? note = null) => new
    {
        clientId, sportId, startedAt = DateTimeOffset.UtcNow.AddHours(-1), durationSeconds = 3600, warmupDone = true, cooldownDone = false,
        exercises = new[] { new { exerciseId = benchId, groupType = "None", notes = note, sets = new[] {
            new { reps = 10, weightKg = 40.0, isWarmup = true }, new { reps = 5, weightKg = weight, isWarmup = false } } } },
    };

    private static object PitchBody(string clientId, Guid sportId, Guid? photoId, int minutes = 90) => new
    {
        clientId, sportId, startedAt = DateTimeOffset.UtcNow.AddMinutes(-minutes - 5), durationSeconds = minutes * 60, intensity = "Hard",
        photoId, timeZoneId = "Europe/Istanbul",
    };

    private static byte[] MakeJpeg(int seed, int quality = 90)
    {
        var rnd = new Random(seed);
        using var img = new Image<Rgb24>(256, 192);
        // Coarse random blocks so the average hash is distinctive per seed.
        for (var by = 0; by < 6; by++)
        for (var bx = 0; bx < 8; bx++)
        {
            var v = (byte)rnd.Next(256);
            for (var y = by * 32; y < by * 32 + 32; y++)
            for (var x = bx * 32; x < bx * 32 + 32; x++)
                img[x, y] = new Rgb24(v, (byte)(255 - v), v);
        }
        img.Metadata.ExifProfile = new SixLabors.ImageSharp.Metadata.Profiles.Exif.ExifProfile();
        img.Metadata.ExifProfile.SetValue(SixLabors.ImageSharp.Metadata.Profiles.Exif.ExifTag.Make, "SecretPhone");
        using var ms = new MemoryStream();
        img.SaveAsJpeg(ms, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = quality });
        return ms.ToArray();
    }

    private static Task<HttpResponseMessage> Upload(HttpClient c, byte[] bytes)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "photo.jpg");
        return c.PostAsync("/api/photos", form);
    }

    [Fact]
    public async Task Catalog_is_seeded_with_sports_exercises_and_programs()
    {
        var (c, _) = await _factory.RegisterAsync("catalog_user");
        var (gym, pitch, _, exercises) = await Catalog(c);
        Assert.True(pitch.RequiresPhoto);
        Assert.True(exercises.Count >= 25);
        Assert.All(exercises, e => Assert.InRange(e.StatWeights.Values.Sum(), 0.99, 1.01));
        var templates = await Read<List<Template>>(await c.GetAsync("/api/templates"));
        Assert.Equal(3, templates.Count(t => t.ProgramKey == "ppl"));
        Assert.Contains(templates, t => t.ProgramKey == "dorm");
        Assert.Equal(gym.Id, (await Read<List<Sport>>(await c.GetAsync("/api/sports"))).First().Id);
    }

    [Fact]
    public async Task Workout_create_is_idempotent_and_feeds_history()
    {
        var (c, _) = await _factory.RegisterAsync("lifter_one");
        var (gym, _, _, ex) = await Catalog(c);
        var bench = ex.Single(e => e.Key == "bench-press");

        var first = await c.PostAsJsonAsync("/api/workouts", StrengthBody("offline-1", gym.Id, bench.Id, 80, "dirsekleri kapat"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var again = await c.PostAsJsonAsync("/api/workouts", StrengthBody("offline-1", gym.Id, bench.Id, 80));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal((await Read<Workout>(first)).Id, (await Read<Workout>(again)).Id);

        await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", StrengthBody("offline-2", gym.Id, bench.Id, 100)));
        var list = await Read<Paged<Workout>>(await c.GetAsync("/api/workouts"));
        Assert.Equal(2, list.TotalCount);

        var history = await Read<History>(await c.GetAsync($"/api/exercises/{bench.Id}/history"));
        Assert.Equal("dirsekleri kapat", history.LastNote);
        Assert.Equal(2, history.Sessions.Count);
        Assert.Equal(114.6, history.BestE1rm); // 100 kg × 5
        Assert.Equal(2, history.LastSets.Count);

        var last = await Read<Workout>(await c.GetAsync($"/api/workouts/last?sportId={gym.Id}"));
        Assert.Equal(500, last.VolumeKg);
    }

    [Fact]
    public async Task Users_cannot_see_each_others_workouts()
    {
        var (a, _) = await _factory.RegisterAsync("owner_a");
        var (b, _) = await _factory.RegisterAsync("intruder_b");
        var (gym, _, _, ex) = await Catalog(a);
        var w = await Read<Workout>(await a.PostAsJsonAsync("/api/workouts", StrengthBody("x1", gym.Id, ex[0].Tracking == "WeightReps" ? ex[0].Id : ex.First(e => e.Tracking == "WeightReps").Id, 50)));
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/workouts/{w.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"/api/workouts/{w.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_then_undo_restores_the_workout()
    {
        var (c, _) = await _factory.RegisterAsync("undo_user");
        var (_, _, run, _) = await Catalog(c);
        var w = await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", new
        {
            clientId = "run-1", sportId = run.Id, startedAt = DateTimeOffset.UtcNow.AddMinutes(-40), durationSeconds = 1800,
            intensity = "Moderate", distanceMeters = 5000, rpe = 6,
        }));
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/workouts/{w.Id}")).StatusCode);
        Assert.Equal(0, (await Read<Paged<Workout>>(await c.GetAsync("/api/workouts"))).TotalCount);
        await Read<Workout>(await c.PostAsync($"/api/workouts/{w.Id}/restore", null));
        Assert.Equal(1, (await Read<Paged<Workout>>(await c.GetAsync("/api/workouts"))).TotalCount);
    }

    [Fact]
    public async Task Photo_rules_required_duplicate_daily_limit_and_review()
    {
        var (c, _) = await _factory.RegisterAsync("pitch_player");
        var (_, pitch, _, _) = await Catalog(c);

        var noPhoto = await c.PostAsJsonAsync("/api/workouts", PitchBody("p0", pitch.Id, null));
        Assert.Equal("PHOTO_REQUIRED", (await noPhoto.Content.ReadFromJsonAsync<ErrorBody>())!.Code);

        var original = MakeJpeg(1);
        var p1 = await Read<Photo>(await Upload(c, original));
        Assert.False(p1.LooksLikeEarlierPhoto);
        Assert.Equal(p1.Id, (await Read<Photo>(await Upload(c, original))).Id); // retried upload is idempotent

        // Stored copy has no EXIF.
        var stored = await c.GetByteArrayAsync($"/api/photos/{p1.Id}");
        using (var img = Image.Load(stored)) Assert.Null(img.Metadata.ExifProfile);

        var w1 = await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", PitchBody("p1", pitch.Id, p1.Id)));
        Assert.Equal("Approved", w1.ReviewStatus);

        // Same photo bytes again after it was used -> duplicate.
        var dup = await Upload(c, original);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal("PHOTO_DUPLICATE", (await dup.Content.ReadFromJsonAsync<ErrorBody>())!.Code);

        // Re-encoded copy of the same picture: accepted but sent to review.
        var similar = await Read<Photo>(await Upload(c, MakeJpeg(1, quality: 60)));
        Assert.True(similar.LooksLikeEarlierPhoto);
        var w2 = await Read<Workout>(await c.PostAsJsonAsync("/api/workouts", PitchBody("p2", pitch.Id, similar.Id)));
        Assert.Equal("PendingReview", w2.ReviewStatus);
        Assert.Equal("similar-photo", w2.ReviewReason);

        // Third photo workout the same day exceeds the default limit (2).
        var p3 = await Read<Photo>(await Upload(c, MakeJpeg(3)));
        var third = await c.PostAsJsonAsync("/api/workouts", PitchBody("p3", pitch.Id, p3.Id));
        Assert.Equal("PHOTO_DAILY_LIMIT", (await third.Content.ReadFromJsonAsync<ErrorBody>())!.Code);

        // Admin sees it in the queue and approves (audited).
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var queue = await Read<Paged<Review>>(await admin.GetAsync("/api/admin/reviews"));
        Assert.Contains(queue.Items, r => r.WorkoutId == w2.Id && r.UserName == "pitch_player");
        var approved = await Read<Review>(await admin.PostAsync($"/api/admin/reviews/{w2.Id}/approve", null));
        Assert.Equal("Approved", approved.Status);
        var audit = await admin.GetStringAsync("/api/admin/audit-logs?action=workout.review.approved");
        Assert.Contains(w2.Id.ToString(), audit);

        // Users cannot see others' photos.
        var (other, _) = await _factory.RegisterAsync("photo_snoop");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/photos/{p1.Id}")).StatusCode);
    }

    [Fact]
    public async Task Non_image_upload_is_rejected()
    {
        var (c, _) = await _factory.RegisterAsync("bad_upload");
        var res = await Upload(c, "not an image at all, just text"u8.ToArray());
        Assert.Equal("PHOTO_INVALID", (await res.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
    }

    [Fact]
    public async Task Admin_can_edit_rules_and_catalog_but_users_cannot()
    {
        var (user, _) = await _factory.RegisterAsync("plain_user");
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/settings/workout-rules")).StatusCode);

        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var rules = await Read<Dictionary<string, JsonElement>>(await admin.GetAsync("/api/admin/settings/workout-rules"));
        var updated = rules.ToDictionary(k => k.Key, v => (object)v.Value);
        updated["maxBackdateDays"] = 3;
        await Read<JsonElement>(await admin.PutAsJsonAsync("/api/admin/settings/workout-rules", updated));
        updated["photoJpegQuality"] = 1;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/settings/workout-rules", updated)).StatusCode);
        Assert.Equal(3, (await Read<Dictionary<string, JsonElement>>(await user.GetAsync("/api/workout-rules")))["maxBackdateDays"].GetInt32());
        updated["photoJpegQuality"] = 80;
        updated["maxBackdateDays"] = 7;
        await Read<JsonElement>(await admin.PutAsJsonAsync("/api/admin/settings/workout-rules", updated));

        var sport = await Read<Sport>(await admin.PostAsJsonAsync("/api/admin/sports", new
        {
            key = "climbing", name = new { tr = "Tırmanış", en = "Climbing" }, icon = "🧗", category = "Strength", loggingMode = "Session",
            tracksDistance = false, isOutdoor = false, requiresPhoto = false, statWeights = new { STR = 0.5, FLX = 0.3, WIL = 0.2 }, sortOrder = 200,
        }));
        Assert.Contains(await Read<List<Sport>>(await user.GetAsync("/api/sports")), s => s.Id == sport.Id);

        var bad = await admin.PostAsJsonAsync("/api/admin/sports", new
        {
            key = "bad-weights", name = new { tr = "X" }, icon = "x", category = "Cardio", loggingMode = "Session",
            statWeights = new { END = 0.5 }, sortOrder = 1,
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task User_templates_and_settings_round_trip()
    {
        var (c, _) = await _factory.RegisterAsync("template_user");
        var (gym, _, _, ex) = await Catalog(c);
        var t = await Read<Template>(await c.PostAsJsonAsync("/api/templates", new
        {
            sportId = gym.Id, name = new { tr = "Benim günüm" }, programKey = "sneaky", dayOrder = 0,
            items = new[] { new { exerciseId = ex[0].Id, groupType = "None", targetSets = 3, targetReps = 10 } },
        }));
        Assert.False(t.IsBuiltIn);
        Assert.Null(t.ProgramKey); // users cannot create programs

        var (other, _) = await _factory.RegisterAsync("template_other");
        Assert.DoesNotContain(await Read<List<Template>>(await other.GetAsync("/api/templates")), x => x.Id == t.Id);

        var settings = await Read<Dictionary<string, JsonElement>>(await c.GetAsync("/api/me/settings"));
        Assert.Equal("Kg", settings["weightUnit"].GetString());
        var put = await Read<Dictionary<string, JsonElement>>(await c.PutAsJsonAsync("/api/me/settings", new
        {
            weightUnit = "Lb", distanceUnit = "Mi", barWeightKg = 15, availablePlatesKg = new[] { 10.0, 20, 5 }, defaultRestSeconds = 120,
            restOverrides = new Dictionary<string, int> { [ex[0].Id.ToString()] = 180 }, restSound = false, restVibration = true, timeZoneId = "Europe/Istanbul",
        }));
        Assert.Equal("Lb", put["weightUnit"].GetString());
        Assert.Equal(20, put["availablePlatesKg"][0].GetDouble());
    }
}
