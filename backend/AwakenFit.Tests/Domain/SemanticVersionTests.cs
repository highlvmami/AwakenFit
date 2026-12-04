using AwakenFit.Domain.Versioning;

namespace AwakenFit.Tests.Domain;

public class SemanticVersionTests
{
    [Theory]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("v2.0", 2, 0, 0)]
    [InlineData("3", 3, 0, 0)]
    [InlineData("1.4.0-beta+5", 1, 4, 0)]
    public void Parses_valid_versions(string input, int major, int minor, int patch)
    {
        Assert.True(SemanticVersion.TryParse(input, out var v));
        Assert.Equal(new SemanticVersion(major, minor, patch), v);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a.b.c")]
    [InlineData("1.2.3.4")]
    [InlineData("1.-2.0")]
    public void Rejects_invalid_versions(string? input) => Assert.False(SemanticVersion.TryParse(input, out _));

    [Theory]
    [InlineData("1.0.0", "1.0.1", -1)]
    [InlineData("1.10.0", "1.9.9", 1)]
    [InlineData("2.0.0", "2.0.0", 0)]
    public void Compares_numerically_not_lexically(string a, string b, int expected) =>
        Assert.Equal(expected, Math.Sign(SemanticVersion.Parse(a).CompareTo(SemanticVersion.Parse(b))));
}
