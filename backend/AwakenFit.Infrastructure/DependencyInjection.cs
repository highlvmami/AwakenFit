using AwakenFit.Application.Admin;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using AwakenFit.Application.Photos;
using AwakenFit.Infrastructure.Files;
using AwakenFit.Infrastructure.Admin;
using AwakenFit.Infrastructure.Auth;
using AwakenFit.Infrastructure.Identity;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Infrastructure;

public static class DependencyInjection
{
    /// <param name="configureDb">Optional override (tests use the in-memory provider).</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config,
        Action<DbContextOptionsBuilder>? configureDb = null)
    {
        services.AddDbContext<AppDbContext>(options =>
        {
            if (configureDb is not null) configureDb(options);
            else options.UseNpgsql(ResolveConnectionString(config),
                // Workouts load exercises + sets; split queries avoid a cartesian explosion.
                npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_.";
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = config.GetValue("Auth:MaxFailedAccessAttempts", 5);
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(config.GetValue("Auth:LockoutMinutes", 15));
                // Spec §2: no e-mail confirmation for now, but the switch exists.
                o.SignIn.RequireConfirmedEmail = config.GetValue("Auth:RequireConfirmedEmail", false);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
        services.Configure<GoogleAuthOptions>(config.GetSection(GoogleAuthOptions.Section));
        services.Configure<SeedOptions>(config.GetSection(SeedOptions.Section));

        services.AddSingleton<TokenService>();
        services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
        services.AddSingleton<IEmailSender, NoOpEmailSender>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        // Stage 14 — G7 account linking, G8 export and deletion
        services.AddScoped<IAccountLinkService, AccountLinkService>();
        services.AddScoped<IPrivacyService, Privacy.PrivacyService>();
        services.AddScoped<IAccountPurger, Privacy.AccountPurger>();
        services.AddScoped<IAccountDeletionJobs, Privacy.AccountDeletionJobs>();
        // Stage 13 — sanctions, view-as-user (P2), statistics, backup status (O3)
        services.AddScoped<ISanctionService, SanctionService>();
        services.AddScoped<IViewAsService, ViewAsService>();
        services.AddScoped<IAdminStatsService, AdminStatsService>();
        services.AddSingleton<IBackupStatusService, BackupStatusService>();
        services.AddScoped<IUserDirectory, UserDirectory>();

        // Stage 9 — chat encryption at rest and Web Push.
        services.AddSingleton<AwakenFit.Application.Social.IMessageCipher, Social.AesGcmMessageCipher>();
        services.AddHttpClient("webpush", c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddSingleton<Social.WebPushSender>();
        services.AddSingleton<AwakenFit.Application.Notifications.IPushSender>(sp => sp.GetRequiredService<Social.WebPushSender>());

        // Stage 11 — weather lookup (I11) and encryption of private files (F2).
        services.AddHttpClient(Privacy.OpenMeteoWeatherService.ClientName, c => c.Timeout = TimeSpan.FromSeconds(5));
        services.AddSingleton<AwakenFit.Application.Workouts.IWeatherService, Privacy.OpenMeteoWeatherService>();
        services.AddSingleton<AwakenFit.Application.Body.IBlobCipher, Privacy.AesGcmBlobCipher>();

        services.Configure<StorageOptions>(config.GetSection(StorageOptions.Section));
        // "database" keeps uploads in PostgreSQL (hosts without a persistent disk, e.g. Render free); default is the local folder.
        if (string.Equals(config[$"{StorageOptions.Section}:Provider"], "database", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IFileStorage, DatabaseFileStorage>();
        else
            services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IImageProcessor, ImageSharpProcessor>();
        return services;
    }

    /// <summary>
    /// ConnectionStrings:Default, or a DATABASE_URL in URI form (postgres://user:pass@host:port/db)
    /// as provided by hosts such as Render.
    /// </summary>
    public static string ResolveConnectionString(IConfiguration config)
    {
        // Database:Url (Database__Url) wins over DATABASE_URL, so a host-linked database can be swapped without unlinking it.
        var url = config["Database:Url"];
        if (string.IsNullOrWhiteSpace(url)) url = config["DATABASE_URL"];
        if (!string.IsNullOrWhiteSpace(url)) return FromDatabaseUrl(url);
        return config.GetConnectionString("Default")
               ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured");
    }

    public static string FromDatabaseUrl(string url)
    {
        var uri = new Uri(url);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            SslMode = uri.Host.Contains('.') ? Npgsql.SslMode.Prefer : Npgsql.SslMode.Disable,
        };
        return builder.ConnectionString;
    }
}
