using AwakenFit.Domain;
using AwakenFit.Domain.Operations;

namespace AwakenFit.Tests.Domain;

public class AppVersionInfoTests
{
    private static readonly string Sha = new('a', 64);

    [Fact]
    public void Valid_update_is_applied_and_hash_lowercased()
    {
        var v = new AppVersionInfo();
        v.Update("1.2.0", "1.0.0", "1.1.0", " https://x/app.apk ", Sha.ToUpperInvariant(), "notes", DateTimeOffset.UtcNow);
        Assert.Equal("1.2.0", v.WebVersion);
        Assert.Equal("https://x/app.apk", v.ApkUrl);
        Assert.Equal(Sha, v.ApkSha256);
    }

    [Fact]
    public void Min_above_latest_is_rejected() =>
        Assert.Throws<DomainException>(() => new AppVersionInfo().Update("1.0.0", "2.0.0", "1.0.0", null, null, "", DateTimeOffset.UtcNow));

    [Fact]
    public void Bad_version_is_rejected() =>
        Assert.Throws<DomainException>(() => new AppVersionInfo().Update("one", "1.0.0", "1.0.0", null, null, "", DateTimeOffset.UtcNow));

    [Fact]
    public void Bad_sha_is_rejected() =>
        Assert.Throws<DomainException>(() => new AppVersionInfo().Update("1.0.0", "1.0.0", "1.0.0", null, "xyz", "", DateTimeOffset.UtcNow));
}
