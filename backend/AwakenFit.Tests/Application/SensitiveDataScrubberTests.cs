using AwakenFit.Application.Common;
using AwakenFit.Application.Sessions;

namespace AwakenFit.Tests.Application;

public class SensitiveDataScrubberTests
{
    [Theory]
    [InlineData("Authorization: Bearer abc.def.ghi", "abc.def.ghi")]
    [InlineData("token eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2lnbmF0dXJl leaked", "eyJhbGciOiJIUzI1NiJ9")]
    [InlineData("{\"password\":\"Hunter123\"}", "Hunter123")]
    [InlineData("/api/x?refreshToken=secretvalue&a=1", "secretvalue")]
    [InlineData("user jinwoo@example.com failed", "jinwoo@example.com")]
    public void Removes_secrets(string input, string secret)
    {
        var output = SensitiveDataScrubber.Scrub(input)!;
        Assert.DoesNotContain(secret, output);
    }

    [Fact]
    public void Leaves_ordinary_text_alone() =>
        Assert.Equal("NullReferenceException at Foo()", SensitiveDataScrubber.Scrub("NullReferenceException at Foo()"));

    [Theory]
    [InlineData("Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/120 Mobile Safari/537.36", "Chrome · Android")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0) Gecko/20100101 Firefox/121.0", "Firefox · Windows")]
    [InlineData(null, "Unknown")]
    public void Describes_devices(string? ua, string expected) => Assert.Equal(expected, DeviceDescriber.Describe(ua, null));

    [Fact]
    public void Client_device_name_wins() => Assert.Equal("AwakenFit Android", DeviceDescriber.Describe("whatever", "AwakenFit Android"));
}
