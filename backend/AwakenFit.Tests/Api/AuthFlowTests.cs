using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace AwakenFit.Tests.Api;

public class AuthFlowTests : IClassFixture<AwakenFactory>
{
    private readonly AwakenFactory _factory;
    public AuthFlowTests(AwakenFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_then_login_then_me()
    {
        var (_, registered) = await _factory.RegisterAsync("sungjinwoo");
        Assert.Contains("User", registered.User.Roles);

        var (client, _) = await _factory.SignInAsync("sungjinwoo@example.com", "Hunter123");
        var me = await client.GetFromJsonAsync<UserBody>("/api/auth/me");
        Assert.Equal("sungjinwoo", me!.UserName);
    }

    [Fact]
    public async Task Duplicate_username_is_rejected_with_code()
    {
        await _factory.RegisterAsync("dupe_user");
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email = "other@example.com", userName = "dupe_user", password = "Hunter123", acceptPrivacy = true });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("USERNAME_TAKEN", (await res.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
    }

    [Fact]
    public async Task Registration_requires_privacy_consent()
    {
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email = "np@example.com", userName = "noprivacy", password = "Hunter123", acceptPrivacy = false });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("PRIVACY_NOT_ACCEPTED", (await res.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
    }

    [Fact]
    public async Task Weak_password_is_rejected()
    {
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email = "weak@example.com", userName = "weakling", password = "short", acceptPrivacy = true });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Account_locks_after_repeated_failures()
    {
        await _factory.RegisterAsync("lockme");
        var client = _factory.CreateClient();
        HttpResponseMessage? last = null;
        for (var i = 0; i < 6; i++)
            last = await client.PostAsJsonAsync("/api/auth/login", new { login = "lockme", password = "wrong-pass1" });

        Assert.Equal(HttpStatusCode.Unauthorized, last!.StatusCode);
        Assert.Equal("ACCOUNT_LOCKED", (await last.Content.ReadFromJsonAsync<ErrorBody>())!.Code);

        var correct = await client.PostAsJsonAsync("/api/auth/login", new { login = "lockme", password = "Hunter123" });
        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_revokes_the_session()
    {
        var (_, auth) = await _factory.RegisterAsync("rotator");
        var anon = _factory.CreateClient(new() { HandleCookies = false });

        var first = await anon.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken });
        first.EnsureSuccessStatusCode();
        var rotated = (await first.Content.ReadFromJsonAsync<AuthBody>())!;
        Assert.NotEqual(auth.RefreshToken, rotated.RefreshToken);

        // Re-using the old token = theft. It fails and kills the session, so the new token dies too.
        var reuse = await anon.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        var afterTheft = await anon.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = rotated.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, afterTheft.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token_and_access()
    {
        var (client, auth) = await _factory.RegisterAsync("leaver");
        (await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = auth.RefreshToken })).EnsureSuccessStatusCode();

        var anon = _factory.CreateClient(new() { HandleCookies = false });
        var refresh = await anon.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Refresh_cookie_is_httponly_and_scoped()
    {
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email = "cookie@example.com", userName = "cookiemonster", password = "Hunter123", acceptPrivacy = true });
        var cookie = res.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("af_refresh="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Google_login_is_disabled_until_configured()
    {
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/auth/google", new { idToken = "x" });
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("FEATURE_DISABLED", (await res.Content.ReadFromJsonAsync<ErrorBody>())!.Code);
    }

    [Fact]
    public async Task Garbage_token_is_unauthorized()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "nope");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
