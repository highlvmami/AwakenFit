using AwakenFit.Domain.Versioning;

namespace AwakenFit.Tests.Domain;

public class UpdatePolicyTests
{
    [Theory]
    [InlineData("0.1.0", "0.1.1", true)]
    [InlineData("0.2.0", "0.1.9", false)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("garbage", "0.1.0", true)]
    [InlineData("0.1.0", "garbage", false)]
    public void Web_update_only_when_server_is_newer(string client, string server, bool expected) =>
        Assert.Equal(expected, UpdatePolicy.IsWebUpdateAvailable(client, server));

    [Theory]
    [InlineData("1.0.0", "1.0.0", "1.0.0", NativeUpdateRequirement.None)]
    [InlineData("1.0.0", "1.0.0", "1.1.0", NativeUpdateRequirement.Optional)]
    [InlineData("1.0.0", "1.1.0", "1.2.0", NativeUpdateRequirement.Required)]
    [InlineData("1.2.0", "1.1.0", "1.2.0", NativeUpdateRequirement.None)]
    [InlineData("not-a-version", "9.0.0", "9.0.0", NativeUpdateRequirement.None)]
    public void Native_requirement(string installed, string min, string latest, NativeUpdateRequirement expected) =>
        Assert.Equal(expected, UpdatePolicy.EvaluateNative(installed, min, latest));
}
