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

        builder.ConfigureTestServices(services =>
        {
            var existing = services.Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)).ToList();
            foreach (var d in existing) services.Remove(d);
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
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
