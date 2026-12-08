using AwakenFit.Domain.FeatureFlags;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Users;
using AwakenFit.Infrastructure.Auth;
using AwakenFit.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AwakenFit.Infrastructure.Persistence;

/// <summary>Applies migrations and seeds roles, singleton rows, default feature flags and the bootstrap admin.</summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        if (db.Database.IsRelational()) await db.Database.MigrateAsync(ct);
        else await db.Database.EnsureCreatedAsync(ct);

        // One-time move from another PostgreSQL host (DbCopy__SourceUrl), before anything is seeded.
        await DatabaseCopier.CopyIfRequestedAsync(db, sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(), logger, ct);

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole<Guid>(role));
        }

        if (!await db.AppVersionInfos.AnyAsync(ct)) db.AppVersionInfos.Add(new AppVersionInfo());
        if (!await db.MaintenanceStates.AnyAsync(ct)) db.MaintenanceStates.Add(new MaintenanceState());
        await SyncWebVersionAsync(db, logger, ct);

        var defaults = new[]
        {
            FeatureFlag.Create(FeatureKeys.Registration, "Self registration (kayıt)", enabled: true),
            FeatureFlag.Create(FeatureKeys.NativeSelfUpdate, "In-app APK update flow", enabled: true),
            FeatureFlag.Create(FeatureKeys.GoogleLogin, "Sign in with Google (G7)", enabled: false),
            FeatureFlag.Create(FeatureKeys.Demo, "One-tap demo account (R1)", enabled: false),
        };
        foreach (var flag in defaults)
        {
            if (!await db.FeatureFlags.AnyAsync(f => f.Key == flag.Key, ct)) db.FeatureFlags.Add(flag);
        }
        await db.SaveChangesAsync(ct);
        await Seed.TrainingSeed.SeedAsync(db, ct);
        await Seed.MotivationSeed.SeedAsync(db, ct);
        await Seed.CharacterSeed.SeedAsync(db, ct);
        await Seed.EconomySeed.SeedAsync(db, ct);
        await Seed.CombatSeed.SeedAsync(db, ct);
        if (sp.GetRequiredService<IOptions<SeedOptions>>().Value.Seasons) await Seed.SeasonSeed.SeedAsync(db, ct);

        await SeedAdminAsync(sp, logger);
    }

    private static async Task SeedAdminAsync(IServiceProvider sp, ILogger logger)
    {
        var seed = sp.GetRequiredService<IOptions<SeedOptions>>().Value;
        if (string.IsNullOrWhiteSpace(seed.AdminEmail) || string.IsNullOrWhiteSpace(seed.AdminPassword)) return;

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync(seed.AdminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                Email = seed.AdminEmail,
                UserName = string.IsNullOrWhiteSpace(seed.AdminUserName) ? "admin" : seed.AdminUserName,
                PrivacyAcceptedAt = DateTimeOffset.UtcNow,
            };
            var result = await users.CreateAsync(admin, seed.AdminPassword);
            if (!result.Succeeded)
            {
                logger.LogError("Admin seed failed: {Errors}", string.Join("; ", result.Errors.Select(e => e.Code)));
                return;
            }
            logger.LogInformation("Bootstrap admin created");
        }

        foreach (var role in new[] { Roles.User, Roles.Admin })
        {
            if (!await users.IsInRoleAsync(admin, role)) await users.AddToRoleAsync(admin, role);
        }
    }

    /// <summary>The frontend build writes wwwroot/version.json; announce that version so stale clients update.</summary>
    private static async Task SyncWebVersionAsync(AppDbContext db, ILogger logger, CancellationToken ct)
    {
        var file = new[] { Path.Combine(AppContext.BaseDirectory, "wwwroot", "version.json"), Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "version.json") }
            .FirstOrDefault(File.Exists);
        if (file is null) return;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(file, ct));
            var deployed = doc.RootElement.GetProperty("webVersion").GetString();
            var info = db.AppVersionInfos.Local.FirstOrDefault() ?? await db.AppVersionInfos.FirstOrDefaultAsync(ct);
            if (deployed is not null && info is not null && info.RaiseWebVersion(deployed, DateTimeOffset.UtcNow))
                logger.LogInformation("Announced web version raised to {Version}", deployed);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Could not read {File}", file);
        }
    }
}
