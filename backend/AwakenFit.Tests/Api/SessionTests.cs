using System.Net;
using System.Net.Http.Json;

namespace AwakenFit.Tests.Api;

public class SessionTests : IClassFixture<AwakenFactory>
{
    private readonly AwakenFactory _factory;
    public SessionTests(AwakenFactory factory) => _factory = factory;

    private sealed record SessionBody(Guid Id, string DeviceName, bool IsCurrent);

    [Fact]
    public async Task Lists_devices_and_signs_one_out()
    {
        var (phone, phoneAuth) = await _factory.RegisterAsync("multidevice");
        var (laptop, _) = await _factory.SignInAsync("multidevice", "Hunter123");

        var list = (await laptop.GetFromJsonAsync<List<SessionBody>>("/api/sessions"))!;
        Assert.Equal(2, list.Count);
        Assert.Single(list, s => s.IsCurrent);

        (await laptop.DeleteAsync($"/api/sessions/{phoneAuth.SessionId}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/api/sessions")).StatusCode);
    }

    [Fact]
    public async Task Sign_out_everywhere_keeps_current_by_default()
    {
        var (a, _) = await _factory.RegisterAsync("everywhere");
        var (b, _) = await _factory.SignInAsync("everywhere", "Hunter123");

        (await b.DeleteAsync("/api/sessions")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await a.GetAsync("/api/sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await b.GetAsync("/api/sessions")).StatusCode);
    }

    [Fact]
    public async Task Cannot_revoke_someone_elses_session()
    {
        var (_, victim) = await _factory.RegisterAsync("victim");
        var (attacker, _) = await _factory.RegisterAsync("attacker");
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.DeleteAsync($"/api/sessions/{victim.SessionId}")).StatusCode);
    }
}
