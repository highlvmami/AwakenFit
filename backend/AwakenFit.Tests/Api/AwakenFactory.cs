using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Tests.Api;

/// <summary>Runs the real API pipeline against an isolated in-memory database.</summary>
public sealed class AwakenFactory : WebApplicationFactory<Program>
{
    public const string AdminLogin = "admin";
    public const string AdminPassword = "Admin12345";
    private readonly string _dbName = "awakenfit-tests-" + Guid.NewGuid();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-0123456789-0123456789-abcdef");
        builder.UseSetting("Seed:AdminEmail", "admin@awakenfit.test");
        builder.UseSetting("Seed:AdminUserName", AdminLogin);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("RateLimits:AuthPerMinute", "1000");
        builder.UseSetting("RateLimits:UploadsPerMinute", "1000");
        builder.UseSetting("Storage:Root", Path.Combine(Path.GetTempPath(), _dbName));
        builder.UseSetting("Serilog:WriteTo:1:Name", "Console");
        builder.UseSetting("Notifications:WorkerEnabled", "false");
        builder.UseSetting("Seed:Seasons", "false");

        builder.ConfigureTestServices(services =>
        {
            var existing = services.Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)).ToList();
            foreach (var d in existing) services.Remove(d);
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
            // I11 — no internet in tests: a fixed storm at latitude 41, nothing elsewhere.
            var weather = services.Where(d => d.ServiceType == typeof(AwakenFit.Application.Workouts.IWeatherService)).ToList();
            foreach (var d in weather) services.Remove(d);
            services.AddSingleton<AwakenFit.Application.Workouts.IWeatherService, FakeWeatherService>();
            // G7 — Google tokens in tests look like "google|subject|email|verified".
            var google = services.Where(d => d.ServiceType == typeof(AwakenFit.Application.Auth.IGoogleTokenValidator)).ToList();
            foreach (var d in google) services.Remove(d);
            services.AddSingleton<AwakenFit.Application.Auth.IGoogleTokenValidator, FakeGoogleValidator>();
        });
    }

    public async Task<(HttpClient Client, AuthBody Auth)> SignInAsync(string login, string password)
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { login, password });
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<AuthBody>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }

    public async Task<(HttpClient Client, AuthBody Auth)> RegisterAsync(string userName, string password = "Hunter123")
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"{userName}@example.com", userName, password, acceptPrivacy = true });
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<AuthBody>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }
}

public sealed record UserBody(Guid Id, string UserName, string Email, List<string> Roles);
public sealed record AuthBody(string AccessToken, string RefreshToken, Guid SessionId, UserBody User);
public sealed record ErrorBody(string Code, string Message);

public sealed class FakeWeatherService : AwakenFit.Application.Workouts.IWeatherService
{
    public Task<AwakenFit.Domain.Workouts.WeatherSnapshot?> GetAsync(double lat, double lng, DateTimeOffset at, CancellationToken ct = default) =>
        Task.FromResult(Math.Round(lat) == 41
            ? new AwakenFit.Domain.Workouts.WeatherSnapshot(95, 18, 6, 30, at)
            : (AwakenFit.Domain.Workouts.WeatherSnapshot?)null);
}

public sealed class FakeGoogleValidator : AwakenFit.Application.Auth.IGoogleTokenValidator
{
    public bool IsConfigured => true;

    public Task<AwakenFit.Application.Auth.GoogleIdentity?> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        var parts = idToken.Split('|');
        return Task.FromResult(parts is ["google", var sub, var email, var verified]
            ? new AwakenFit.Application.Auth.GoogleIdentity(sub, email, verified == "1", "Test")
            : null);
    }
}
