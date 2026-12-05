using AwakenFit.Domain.Operations;

namespace AwakenFit.Tests.Domain;

public class AppVersionRaiseTests
{
    [Fact]
    public void Deployed_bundle_raises_but_never_lowers_the_web_version()
    {
        var info = new AppVersionInfo();
        Assert.True(info.RaiseWebVersion("0.5.0", DateTimeOffset.UtcNow));
        Assert.Equal("0.5.0", info.WebVersion);
        Assert.False(info.RaiseWebVersion("0.5.0", DateTimeOffset.UtcNow));
        Assert.False(info.RaiseWebVersion("0.4.0", DateTimeOffset.UtcNow));
        Assert.False(info.RaiseWebVersion("garbage", DateTimeOffset.UtcNow));
        Assert.Equal("0.5.0", info.WebVersion);
    }
}
