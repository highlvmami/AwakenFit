using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Combat;
using AwakenFit.Application.Common;
using AwakenFit.Application.Competition;
using AwakenFit.Application.Economy;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Users;
using AwakenFit.Domain.Workouts;
using AwakenFit.Infrastructure.Identity;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Api.Demo;

public sealed record DemoStatusDto(bool Enabled, bool Ready, string UserName, DateTimeOffset? CreatedAt, int Workouts, int Level);

/// <summary>
/// R1 — the demo account: a hunter with six weeks of training, stats, gear, a class, battles, achievements, friends and a guild.
/// Everything is produced by the real game rules (workouts are rebuilt into XP, battles are fought through the combat service), so
/// the demo shows what a real user would see. It needs nothing from the internet, so it works on a local server too.
/// Reset with one command: <c>dotnet AwakenFit.Api.dll --reset-demo</c> (or the admin panel).
/// </summary>
public sealed class DemoService(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<DemoService> log)
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public string UserName => config.GetValue<string>("Demo:UserName") ?? "demo";

    private static readonly (string Name, string Icon)[] Friends = [("demo_ayse", "🏃‍♀️"), ("demo_mert", "🏋️"), ("demo_zeynep", "🚴")];

    public async Task<DemoStatusDto> StatusAsync(CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var enabled = await EnabledAsync(scope.ServiceProvider, ct);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.IsDemo && u.UserName == UserName, ct);
        if (user is null) return new DemoStatusDto(enabled, false, UserName, null, 0, 0);
        var workouts = await db.Workouts.CountAsync(w => w.UserId == user.Id && w.DeletedAt == null, ct);
        var level = (await scope.ServiceProvider.GetRequiredService<IProgressionService>().GetForUserAsync(user.Id, ct)).Level;
        return new DemoStatusDto(enabled, true, UserName, user.CreatedAt, workouts, level);
    }

    public async Task<bool> EnabledAsync(IServiceProvider sp, CancellationToken ct) =>
        config.GetValue("Demo:Enabled", false)
        || await sp.GetRequiredService<Application.FeatureFlags.IFeatureFlagService>()
            .IsEnabledAsync(Domain.FeatureFlags.FeatureKeys.Demo, Domain.FeatureFlags.FeatureContext.Anonymous, ct);

    /// <summary>The demo user's id, creating the account (and its history) the first time.</summary>
    public async Task<Guid> EnsureAsync(CancellationToken ct = default)
    {
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var id = await db.Users.Where(u => u.IsDemo && u.UserName == UserName).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);
            if (id is { } found) return found;
        }
        return await ResetAsync(ct);
    }

    /// <summary>Deletes the demo account and its friends, then builds them again from scratch.</summary>
    public async Task<Guid> ResetAsync(CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            using (var scope = scopes.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var names = Friends.Select(f => f.Name).Append(UserName).ToList();
                var clash = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => names.Contains(u.UserName!) && !u.IsDemo, ct);
                if (clash is not null)
                    throw new ConflictException("DEMO_NAME_TAKEN", $"'{clash.UserName}' belongs to a real account; set Demo:UserName to another name");
                var old = await db.Users.Where(u => u.IsDemo).Select(u => u.Id).ToListAsync(ct);
                var purger = scope.ServiceProvider.GetRequiredService<IAccountPurger>();
                foreach (var id in old) await purger.PurgeAsync(id, ct);
            }

            var now = DateTimeOffset.UtcNow;
            var demo = await CreateUserAsync(UserName, now.AddDays(-60), ct);
            var friends = new List<Guid>();
            foreach (var (name, _) in Friends) friends.Add(await CreateUserAsync(name, now.AddDays(-50), ct));

            await TrainAsync(demo, 42, sessionsPerWeek: 4, weeks: 6, ct);
            for (var i = 0; i < friends.Count; i++) await TrainAsync(friends[i], 100 + i, sessionsPerWeek: 3 - (i % 2), weeks: 5, ct);
            await BefriendAsync(demo, friends, ct);
            await PlayAsync(demo, friends, ct);

            using (var scope = scopes.CreateScope())
            {
                var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                audit.Record(AuditActions.DemoReset, "User", demo.ToString(), null, new { friends = friends.Count });
                await db.SaveChangesAsync(ct);
            }
            log.LogInformation("Demo account {UserName} ready", UserName);
            return demo;
        }
        finally
        {
            Gate.Release();
        }
    }

    // ------------------------------------------------------------------------------------------------ building blocks

    private async Task<Guid> CreateUserAsync(string name, DateTimeOffset createdAt, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = name, Email = $"{name}@demo.awakenfit.local", EmailConfirmed = true, CreatedAt = createdAt, PrivacyAcceptedAt = createdAt,
            PreferredLanguage = "tr", IsDemo = true,
        };
        // A long random password nobody knows: the demo is entered only through the demo button.
        var created = await users.CreateAsync(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "aA1!");
        if (!created.Succeeded) throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, Roles.User);
        return user.Id;
    }

    /// <summary>Six weeks of mixed training, written directly (the normal 7-day back-dating limit does not apply) and then rebuilt.</summary>
    private async Task TrainAsync(Guid uid, int seed, int sessionsPerWeek, int weeks, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
        var rules = (await settings.GetWorkoutRulesAsync(ct)) with { MaxBackdateDays = 7 * weeks + 2 };
        var sports = await db.Sports.AsNoTracking().ToDictionaryAsync(s => s.Key, ct);
        var exercises = await db.Exercises.AsNoTracking().ToDictionaryAsync(e => e.Key, ct);
        var byId = exercises.Values.ToDictionary(e => e.Id);
        var random = new Random(seed);
        var now = DateTimeOffset.UtcNow;
        var count = 0;
        var attempt = 0;
        Sport? Session(string key) => sports.TryGetValue(key, out var x) && x.IsActive && !x.RequiresPhoto && x.LoggingMode == LoggingMode.Session ? x : null;
        WorkoutInput SessionInput(Sport sport, DateTimeOffset start, string key) => new(sport.Id, start, 1800 + random.Next(0, 2400),
            key == "yoga" ? Intensity.Easy : Intensity.Moderate,
            key switch { "running" => 4000 + random.Next(0, 4000), "cycling" => 12000 + random.Next(0, 15000), _ => null }, 6, null, true, false, null,
            null, "Europe/Istanbul", []);

        for (var day = 7 * weeks; day >= 1; day--)
        {
            // Roughly sessionsPerWeek days a week, more often lately (a growing habit), never two days in a row skipped at the end.
            var chance = sessionsPerWeek / 7.0 + (7 * weeks - day) / (7.0 * weeks) * 0.15;
            if (random.NextDouble() > chance && day > 2) continue;
            var start = new DateTimeOffset(now.UtcDateTime.Date.AddDays(-day).AddHours(15 + random.Next(0, 4)), TimeSpan.Zero);
            var kind = attempt++ % 5;
            Workout? workout = null;
            if (kind is 0 or 2 && sports.TryGetValue("fitness", out var fitness) && fitness.IsActive && !fitness.RequiresPhoto)
            {
                var strength = kind == 0
                    ? new[] { ("bench-press", 40.0 + count), ("barbell-row", 35.0 + count), ("overhead-press", 25.0 + count / 2.0) }
                    : new[] { ("back-squat", 50.0 + count * 1.5), ("deadlift", 60.0 + count * 2), ("romanian-deadlift", 40.0 + count) };
                var list = strength.Where(x => exercises.ContainsKey(x.Item1)).Select(x => new ExerciseInput(exercises[x.Item1].Id, null, GroupType.None, null,
                    Enumerable.Range(0, 3).Select(_ => new SetInput(8 + random.Next(0, 3), Math.Round(x.Item2), null, null, 7 + random.Next(0, 2), false))
                        .ToList())).ToList();
                var input = new WorkoutInput(fitness.Id, start, 3000 + random.Next(0, 900), Intensity.Hard, null, 8, null, true, true, null, null,
                    "Europe/Istanbul", list);
                try { workout = Workout.Create(uid, $"demo-{seed}-{day}", input, fitness, byId, rules, now); }
                catch (AwakenFit.Domain.DomainException e) { log.LogWarning("Demo strength workout skipped: {Reason}", e.Message); }
            }
            if (workout is null)
            {
                var key = kind switch { 3 => "cycling", 4 => count % 2 == 0 ? "football" : "yoga", _ => "running" };
                var sport = Session(key) ?? Session("running") ?? sports.Values.FirstOrDefault(x => x.IsActive && !x.RequiresPhoto && x.LoggingMode == LoggingMode.Session);
                if (sport is null) break;
                try { workout = Workout.Create(uid, $"demo-{seed}-{day}", SessionInput(sport, start, sport.Key), sport, byId, rules, now); }
                catch (AwakenFit.Domain.DomainException e) { log.LogWarning("Demo workout skipped: {Reason}", e.Message); continue; }
            }
            db.Workouts.Add(workout);
            count++;
        }
        // Wallet top-up so the market, enhancing and guilds can be shown.
        db.WalletTransactions.Add(WalletTransaction.Create(uid, 6000, 150, WalletReasons.Admin, "demo", 1, DateOnly.FromDateTime(now.UtcDateTime), now));
        await db.SaveChangesAsync(ct);
        await scope.ServiceProvider.GetRequiredService<IProgressionService>().RebuildAsync(uid, null, ct);
        await scope.ServiceProvider.GetRequiredService<ICompetitionTracker>().RefreshAsync(uid, ct);
    }

    private async Task BefriendAsync(Guid demo, IReadOnlyList<Guid> friends, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        foreach (var f in friends)
        {
            var link = Domain.Social.Friendship.Request(f, demo, now.AddDays(-40));
            link.Accept(demo, now.AddDays(-40));
            db.Friendships.Add(link);
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The parts that go through the game services as the demo user: stat points, gear, class, battles, guild.</summary>
    private async Task PlayAsync(Guid demo, IReadOnlyList<Guid> friends, CancellationToken ct)
    {
        await ActAsAsync(demo, UserName, "stats", async sp =>
        {
            var progression = sp.GetRequiredService<IProgressionService>();
            var p = await progression.GetMineAsync(ct);
            if (p.FreePoints > 0)
            {
                var half = p.FreePoints / 2;
                await progression.AllocateAsync(new AllocateRequest(new Dictionary<string, int> { ["STR"] = half, ["END"] = p.FreePoints - half }), ct);
            }
            await progression.AcknowledgeLevelAsync((await progression.GetMineAsync(ct)).Level, ct);
        }, ct);

        await ActAsAsync(demo, UserName, "gear", async sp =>
        {
            var gear = sp.GetRequiredService<IGearService>();
            var economy = sp.GetRequiredService<IEconomyService>();
            var db = sp.GetRequiredService<AppDbContext>();
            var level = (await sp.GetRequiredService<IProgressionService>().GetMineAsync(ct)).Level;
            var catalog = await gear.CatalogAsync(ct);
            var picks = catalog.Where(c => c.Value.Slot is not null && c.Value.Kind == ItemKind.Equipment && c.Value.MinLevel <= level)
                .GroupBy(c => c.Value.Slot).Select(g => g.OrderByDescending(c => c.Value.MinLevel).First().Key).ToList();
            var extras = catalog.Where(c => c.Value.Kind is ItemKind.Chest or ItemKind.Consumable).Take(3).Select(c => c.Key);
            var xp = (await db.UserProgress.AsNoTracking().FirstAsync(p => p.UserId == demo, ct)).TotalXp;
            foreach (var key in picks) await gear.AddAsync(demo, key, 1, "demo", xp, ct);
            foreach (var key in extras) await gear.AddAsync(demo, key, 2, "demo", xp, ct);
            await db.SaveChangesAsync(ct);
            var inventory = await economy.GetInventoryAsync(ct);
            foreach (var item in inventory.Items.Where(i => picks.Contains(i.ItemKey)))
            {
                try { await economy.EquipAsync(item.Id, ct); }
                catch (Exception e) when (e is not OperationCanceledException) { log.LogDebug(e, "Demo equip skipped"); }
            }
        }, ct);

        await ActAsAsync(demo, UserName, "class", async sp =>
        {
            var combat = sp.GetRequiredService<ICombatService>();
            var classes = await combat.GetClassesAsync(ct);
            var pick = classes.Classes.FirstOrDefault(c => c.Recommended) ?? classes.Classes.FirstOrDefault();
            if (classes.CanChoose && pick is not null) await combat.AwakenAsync(pick.Key, ct);
        }, ct);

        await ActAsAsync(demo, UserName, "battles", async sp =>
        {
            var combat = sp.GetRequiredService<ICombatService>();
            var overview = await combat.GetOverviewAsync(ct);
            foreach (var gate in overview.Gates.Where(g => g.Blocked is null).OrderBy(g => g.MinLevel).Take(3))
            {
                try { await combat.EnterGateAsync(gate.Key, ct); }
                catch (Exception e) when (e is not OperationCanceledException) { log.LogDebug(e, "Demo gate skipped"); }
            }
        }, ct);

        Guid? guildId = null;
        await ActAsAsync(demo, UserName, "guild", async sp =>
        {
            var guilds = sp.GetRequiredService<IGuildService>();
            var detail = await guilds.CreateAsync(new SaveGuildRequest("Uyanmış Avcılar", "UYN", "Demo loncası: birlikte antrenman, birlikte raid.", "⚔️",
                GuildJoinPolicy.Open), ct);
            guildId = detail.Guild.Id;
        }, ct);
        if (guildId is { } gid)
            for (var i = 0; i < friends.Count; i++)
                await ActAsAsync(friends[i], Friends[i].Name, "guild-join", sp => sp.GetRequiredService<IGuildService>().JoinAsync(gid, ct), ct);
    }

    /// <summary>
    /// Runs <paramref name="work"/> in a fresh scope as if <paramref name="userId"/> were signed in. The work runs with a suppressed
    /// execution context, so the caller's own HTTP request (if any) is never touched. Failures are logged and skipped: the demo is
    /// still usable without that part.
    /// </summary>
    private async Task ActAsAsync(Guid userId, string userName, string step, Func<IServiceProvider, Task> work, CancellationToken ct)
    {
        Task task;
        using (ExecutionContext.SuppressFlow())
        {
            task = Task.Run(async () =>
            {
                using var scope = scopes.CreateScope();
                var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
                accessor.HttpContext = new DefaultHttpContext
                {
                    RequestServices = scope.ServiceProvider,
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()), new Claim(JwtRegisteredClaimNames.UniqueName, userName),
                        new Claim(ClaimTypes.Role, Roles.User),
                    ], "demo")),
                };
                try
                {
                    await work(scope.ServiceProvider);
                }
                finally
                {
                    accessor.HttpContext = null;
                }
            }, ct);
        }
        try
        {
            await task;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "Demo step {Step} skipped", step);
        }
    }
}
