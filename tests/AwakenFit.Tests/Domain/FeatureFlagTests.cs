using AwakenFit.Domain;
using AwakenFit.Domain.FeatureFlags;

namespace AwakenFit.Tests.Domain;

public class FeatureFlagTests
{
    private static FeatureFlag Flag(bool enabled, int percent = 100, string[]? roles = null, Guid[]? users = null)
    {
        var f = FeatureFlag.Create("test.flag", "t");
        f.Update("t", enabled, percent, roles ?? Array.Empty<string>(), users ?? Array.Empty<Guid>(), DateTimeOffset.UtcNow);
        return f;
    }

    [Fact]
    public void Disabled_flag_is_off_for_everyone()
    {
        var uid = Guid.NewGuid();
        Assert.False(Flag(false, users: new[] { uid }).IsEnabledFor(new FeatureContext(uid, new[] { "Admin" })));
    }

    [Fact]
    public void Fully_rolled_out_flag_is_on_even_for_anonymous() =>
        Assert.True(Flag(true).IsEnabledFor(FeatureContext.Anonymous));

    [Fact]
    public void Role_restricted_flag_only_matches_that_role()
    {
        var flag = Flag(true, roles: new[] { "Admin" });
        Assert.True(flag.IsEnabledFor(new FeatureContext(Guid.NewGuid(), new[] { "admin" })));
        Assert.False(flag.IsEnabledFor(new FeatureContext(Guid.NewGuid(), new[] { "User" })));
        Assert.False(flag.IsEnabledFor(FeatureContext.Anonymous));
    }

    [Fact]
    public void User_allow_list_wins()
    {
        var uid = Guid.NewGuid();
        var flag = Flag(true, percent: 0, users: new[] { uid });
        Assert.True(flag.IsEnabledFor(new FeatureContext(uid, Array.Empty<string>())));
        Assert.False(flag.IsEnabledFor(new FeatureContext(Guid.NewGuid(), Array.Empty<string>())));
    }

    [Fact]
    public void Percentage_rollout_is_stable_and_roughly_proportional()
    {
        var flag = Flag(true, percent: 30);
        var ids = Enumerable.Range(0, 5000).Select(_ => Guid.NewGuid()).ToList();
        var on = ids.Count(id => flag.IsEnabledFor(new FeatureContext(id, Array.Empty<string>())));
        Assert.InRange(on / 5000.0, 0.25, 0.35);

        var someone = ids[0];
        var first = flag.IsEnabledFor(new FeatureContext(someone, Array.Empty<string>()));
        Assert.Equal(first, flag.IsEnabledFor(new FeatureContext(someone, Array.Empty<string>())));
    }

    [Fact]
    public void Growing_the_percentage_never_turns_a_user_off()
    {
        var id = Guid.NewGuid();
        var bucket = FeatureFlag.Bucket("test.flag", id);
        for (var p = bucket + 1; p <= 100; p++)
            Assert.True(Flag(true, percent: p).IsEnabledFor(new FeatureContext(id, Array.Empty<string>())));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Percent_out_of_range_is_rejected(int percent) =>
        Assert.Throws<DomainException>(() => Flag(true, percent));

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("Ümlaut")]
    public void Invalid_keys_are_rejected(string key) =>
        Assert.Throws<DomainException>(() => FeatureFlag.NormalizeKey(key));

    [Fact]
    public void Keys_are_lowercased() => Assert.Equal("auth.google", FeatureFlag.NormalizeKey(" Auth.Google "));
}
