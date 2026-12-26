using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AwakenFit.Tests.Api;

/// <summary>Stage 11 — GPS routes, weather bonus, camera verification, voice commands, body measurements and progress photos.</summary>
public sealed class AdvancedTrainingApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const double MetersPerDegree = 111_195;
    private readonly AwakenFactory _factory;

    public AdvancedTrainingApiTests(AwakenFactory factory) => _factory = factory;

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return string.IsNullOrEmpty(body) ? new JsonObject() : JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code;

    private static async Task<(Guid Gym, Guid Run, Dictionary<string, Guid> Exercises)> Catalog(HttpClient c)
    {
        var sports = (await Read(await c.GetAsync("/api/sports"))).AsArray();
        Guid Sport(string key) => sports.First(s => s!["key"]!.GetValue<string>() == key)!["id"]!.GetValue<Guid>();
        var gym = Sport("fitness");
        var ex = (await Read(await c.GetAsync($"/api/exercises?sportId={gym}"))).AsArray()
            .ToDictionary(e => e!["key"]!.GetValue<string>(), e => e!["id"]!.GetValue<Guid>());
        return (gym, Sport("running"), ex);
    }

    /// <summary>A straight route north: a point every <paramref name="seconds"/> seconds, <paramref name="meters"/> apart.</summary>
    private static object[] Route(DateTimeOffset start, int count, int seconds, double meters, double lat = 39.9) =>
        Enumerable.Range(0, count).Select(i => (object)new
        {
            lat = lat + i * meters / MetersPerDegree, lng = 32.85, t = start.AddSeconds(i * seconds).ToUnixTimeMilliseconds(), acc = 8.0,
        }).ToArray();

    private static object Run(string clientId, Guid sport, DateTimeOffset start, int seconds, object[]? route = null, object? weatherAt = null,
        double? distance = null) => new
    {
        clientId, sportId = sport, startedAt = start, durationSeconds = seconds, intensity = "Moderate", distanceMeters = distance, route, weatherAt,
    };

    private static byte[] Jpeg()
    {
        using var img = new Image<Rgb24>(160, 120);
        for (var y = 0; y < 120; y++)
        for (var x = 0; x < 160; x++)
            img[x, y] = new Rgb24((byte)x, (byte)(y * 2), 120);
        using var ms = new MemoryStream();
        img.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    // ------------------------------------------------------------------------------------------------ B1 GPS

    [Fact]
    public async Task Route_sets_the_distance_and_stays_private()
    {
        var (c, _) = await _factory.RegisterAsync("gps_runner");
        var (other, _) = await _factory.RegisterAsync("gps_other");
        var (gym, run, _) = await Catalog(c);
        var start = DateTimeOffset.UtcNow.AddMinutes(-20);

        var w = await Read(await c.PostAsJsonAsync("/api/workouts", Run("gps-1", run, start, 600, Route(start, 61, 10, 25), distance: 9000)));
        var id = w["id"]!.GetValue<Guid>();
        Assert.True(w["hasRoute"]!.GetValue<bool>());
        Assert.InRange(w["distanceMeters"]!.GetValue<double>(), 1490, 1510); // the route wins over the typed 9 km
        Assert.Equal("Approved", w["reviewStatus"]!.GetValue<string>());

        var route = await Read(await c.GetAsync($"/api/workouts/{id}/route"));
        Assert.Equal(61, route["points"]!.AsArray().Count);
        Assert.Equal(600, route["movingSeconds"]!.GetValue<int>());
        Assert.Equal(9, route["avgSpeedKmh"]!.GetValue<double>(), 0);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/workouts/{id}/route")).StatusCode);

        // Editing without a route keeps it; an empty list removes it.
        var kept = await Read(await c.PutAsJsonAsync($"/api/workouts/{id}", Run("gps-1", run, start, 600, distance: 9000)));
        Assert.True(kept["hasRoute"]!.GetValue<bool>());
        Assert.InRange(kept["distanceMeters"]!.GetValue<double>(), 1490, 1510);
        var removed = await Read(await c.PutAsJsonAsync($"/api/workouts/{id}", Run("gps-1", run, start, 600, [], distance: 1400)));
        Assert.False(removed["hasRoute"]!.GetValue<bool>());
        Assert.Equal(1400, removed["distanceMeters"]!.GetValue<double>());
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/workouts/{id}/route")).StatusCode);

        Assert.Equal("ROUTE_TIME_MISMATCH", await Code(await c.PostAsJsonAsync("/api/workouts",
            Run("gps-2", run, start, 600, Route(start.AddHours(-3), 10, 10, 25)))));
        Assert.Equal("ROUTE_NOT_SUPPORTED", await Code(await c.PostAsJsonAsync("/api/workouts", new
        {
            clientId = "gps-3", sportId = gym, startedAt = start, durationSeconds = 600, route = Route(start, 10, 10, 25), exercises = Array.Empty<object>(),
        })));
    }

    [Fact]
    public async Task Vehicle_route_goes_to_review_and_staff_can_open_it()
    {
        var (c, _) = await _factory.RegisterAsync("gps_driver");
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (_, run, _) = await Catalog(c);
        var start = DateTimeOffset.UtcNow.AddMinutes(-30);
        var w = await Read(await c.PostAsJsonAsync("/api/workouts", Run("car-1", run, start, 300, Route(start, 60, 5, 100))));
        Assert.Equal("PendingReview", w["reviewStatus"]!.GetValue<string>());

        var route = await Read(await admin.GetAsync($"/api/admin/reviews/{w["id"]}/route"));
        Assert.True(route["maxSpeedKmh"]!.GetValue<double>() > 60);

        var normal = await Read(await c.PostAsJsonAsync("/api/workouts", Run("walk-1", run, start.AddMinutes(-40), 600, Route(start.AddMinutes(-40), 61, 10, 25))));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/reviews/{normal["id"]}/route")).StatusCode);
    }

    // ------------------------------------------------------------------------------------------------ I11 weather

    [Fact]
    public async Task Outdoor_workout_in_a_storm_earns_the_storm_hunter_bonus()
    {
        var (c, _) = await _factory.RegisterAsync("wx_runner");
        var (gym, run, ex) = await Catalog(c);
        var start = DateTimeOffset.UtcNow.AddHours(-3);
        var stormy = await Read(await c.PostAsJsonAsync("/api/workouts", Run("wx-1", run, start, 1800, weatherAt: new { lat = 41.01, lng = 28.98 }, distance: 5000)));
        Assert.Equal(95, stormy["weather"]!["code"]!.GetValue<int>());
        Assert.Equal("storm-hunter", stormy["weatherBonusKey"]!.GetValue<string>());

        // The route's first point is used when no place is given.
        var routed = await Read(await c.PostAsJsonAsync("/api/workouts", Run("wx-2", run, start.AddHours(-2), 600, Route(start.AddHours(-2), 61, 10, 25, lat: 41.2))));
        Assert.Equal("storm-hunter", routed["weatherBonusKey"]!.GetValue<string>());

        var calm = await Read(await c.PostAsJsonAsync("/api/workouts", Run("wx-3", run, start.AddHours(-5), 1800, weatherAt: new { lat = 39.9, lng = 32.8 }, distance: 5000)));
        Assert.Null(calm["weather"]);

        // Indoor sports never get weather.
        var indoor = await Read(await c.PostAsJsonAsync("/api/workouts", new
        {
            clientId = "wx-4", sportId = gym, startedAt = start.AddHours(-8), durationSeconds = 1200, weatherAt = new { lat = 41.0, lng = 29.0 },
            exercises = new[] { new { exerciseId = ex["push-up"], groupType = "None", sets = new[] { new { reps = 10, isWarmup = false } } } },
        }));
        Assert.Null(indoor["weather"]);

        var info = await Read(await c.GetAsync("/api/training/advanced"));
        Assert.Contains(info["weatherBonuses"]!.AsArray(), b => b!["key"]!.GetValue<string>() == "storm-hunter");
    }

    // ------------------------------------------------------------------------------------------------ B2 camera

    [Fact]
    public async Task Camera_counted_reps_mark_the_workout_verified()
    {
        var (c, _) = await _factory.RegisterAsync("cam_user");
        var (gym, _, ex) = await Catalog(c);
        object Body(string id, Guid exercise, int? camera) => new
        {
            clientId = id, sportId = gym, startedAt = DateTimeOffset.UtcNow.AddHours(-1), durationSeconds = 900,
            exercises = new[] { new { exerciseId = exercise, groupType = "None", cameraReps = camera,
                sets = new[] { new { reps = 20, isWarmup = false }, new { reps = 20, isWarmup = false } } } },
        };
        var verified = await Read(await c.PostAsJsonAsync("/api/workouts", Body("cam-1", ex["push-up"], 41)));
        Assert.True(verified["cameraVerified"]!.GetValue<bool>());
        Assert.True(verified["exercises"]![0]!["cameraVerified"]!.GetValue<bool>());
        Assert.Equal(41, verified["exercises"]![0]!["cameraReps"]!.GetValue<int>());

        var short_ = await Read(await c.PostAsJsonAsync("/api/workouts", Body("cam-2", ex["push-up"], 30)));
        Assert.False(short_["cameraVerified"]!.GetValue<bool>());

        Assert.Equal("CAMERA_NOT_SUPPORTED", await Code(await c.PostAsJsonAsync("/api/workouts", Body("cam-3", ex["bench-press"], 40))));
    }

    // ------------------------------------------------------------------------------------------------ M8 voice

    [Fact]
    public async Task Voice_command_is_understood_but_not_saved()
    {
        var (c, _) = await _factory.RegisterAsync("voice_user");
        var (gym, run, ex) = await Catalog(c);
        var draft = await Read(await c.PostAsJsonAsync("/api/training/voice", new { text = "Sistem, şınav kaydet, yirmi tekrar", language = "tr" }));
        Assert.True(draft["recognized"]!.GetValue<bool>());
        Assert.Equal(ex["push-up"], draft["exerciseId"]!.GetValue<Guid>());
        Assert.Equal(gym, draft["sportId"]!.GetValue<Guid>());
        Assert.Equal(20, draft["reps"]!.GetValue<int>());

        var session = await Read(await c.PostAsJsonAsync("/api/training/voice", new { text = "beş kilometre koşu otuz dakika" }));
        Assert.Equal(run, session["sportId"]!.GetValue<Guid>());
        Assert.Equal(30, session["durationMinutes"]!.GetValue<int>());

        Assert.Equal(0, (await Read(await c.GetAsync("/api/workouts")))["totalCount"]!.GetValue<int>());
        Assert.Equal("VOICE_INVALID", await Code(await c.PostAsJsonAsync("/api/training/voice", new { text = " " })));
    }

    // ------------------------------------------------------------------------------------------------ F2 body

    [Fact]
    public async Task Measurements_are_one_per_day_and_private()
    {
        var (c, _) = await _factory.RegisterAsync("body_user");
        var first = await Read(await c.PutAsJsonAsync("/api/body/measurements/2026-11-01", new { weightKg = 82.04, waistCm = 90 }));
        Assert.Equal(82.0, first["weightKg"]!.GetValue<double>());
        await Read(await c.PutAsJsonAsync("/api/body/measurements/2026-12-01", new { weightKg = 79.5, waistCm = 86, note = "kesim" }));
        var replaced = await Read(await c.PutAsJsonAsync("/api/body/measurements/2026-12-01", new { weightKg = 79.1 }));
        Assert.Null(replaced["waistCm"]);

        var list = await Read(await c.GetAsync("/api/body/measurements"));
        Assert.Equal(2, list["items"]!.AsArray().Count);
        Assert.Equal(82.0, list["first"]!["weightKg"]!.GetValue<double>());
        Assert.Equal(79.1, list["latest"]!["weightKg"]!.GetValue<double>());

        Assert.Equal("MEASUREMENT_INVALID", await Code(await c.PutAsJsonAsync("/api/body/measurements/2026-12-02", new { weightKg = 5 })));
        Assert.Equal("MEASUREMENT_EMPTY", await Code(await c.PutAsJsonAsync("/api/body/measurements/2026-12-02", new { })));

        var (other, _) = await _factory.RegisterAsync("body_other");
        Assert.Empty((await Read(await other.GetAsync("/api/body/measurements")))["items"]!.AsArray());
        await Read(await c.DeleteAsync("/api/body/measurements/2026-11-01"));
        Assert.Single((await Read(await c.GetAsync("/api/body/measurements")))["items"]!.AsArray());
    }

    [Fact]
    public async Task Progress_photos_are_encrypted_on_disk_and_only_the_owner_sees_them()
    {
        var (c, auth) = await _factory.RegisterAsync("photo_owner");
        var (other, _) = await _factory.RegisterAsync("photo_other");
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);

        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Jpeg());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "front.jpg");
        form.Add(new StringContent("2026-12-01"), "takenOn");
        form.Add(new StringContent("Front"), "pose");
        form.Add(new StringContent("4. hafta"), "note");
        var photo = await Read(await c.PostAsync("/api/body/photos", form));
        var id = photo["id"]!.GetValue<Guid>();
        Assert.Equal("Front", photo["pose"]!.GetValue<string>());

        var list = await Read(await c.GetAsync("/api/body/photos"));
        Assert.Single(list.AsArray());
        var bytes = await (await c.GetAsync($"/api/body/photos/{id}")).Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xFF, 0xD8 }, bytes.Take(2).ToArray()); // a JPEG once decrypted

        var root = _factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Storage:Root"]!;
        var stored = await File.ReadAllBytesAsync(Path.Combine(root, "private", auth.User.Id.ToString("N"), $"{id:N}.bin"));
        Assert.NotEqual(new byte[] { 0xFF, 0xD8 }, stored.Take(2).ToArray()); // never a plain JPEG at rest

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/body/photos/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/body/photos/{id}")).StatusCode);

        await Read(await c.DeleteAsync($"/api/body/photos/{id}"));
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/body/photos/{id}")).StatusCode);
    }

    [Fact]
    public async Task Advanced_settings_are_admin_only_and_validated()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var (u, _) = await _factory.RegisterAsync("adv_user");
        Assert.Equal(HttpStatusCode.Forbidden, (await u.GetAsync("/api/admin/settings/advanced-training")).StatusCode);
        var s = await Read(await admin.GetAsync("/api/admin/settings/advanced-training"));
        s["camera"]!["verifiedBonus"] = 9;
        Assert.Equal("ADVANCED_INVALID", await Code(await admin.PutAsJsonAsync("/api/admin/settings/advanced-training", s)));
        s["camera"]!["verifiedBonus"] = 0.2;
        var saved = await Read(await admin.PutAsJsonAsync("/api/admin/settings/advanced-training", s));
        Assert.Equal(0.2, saved["camera"]!["verifiedBonus"]!.GetValue<double>());
    }
}
