using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Settings;

namespace AwakenFit.Tests.Domain;

public class UiPreferencesTests
{
    [Fact]
    public void Defaults_are_valid()
    {
        new UiPreferences().Validate();
        new UiDefaults().Validate();
    }

    [Theory]
    [InlineData("neon", "normal", "default", "auto")]
    [InlineData("system", "huge", "default", "auto")]
    [InlineData("system", "normal", "rainbow", "auto")]
    [InlineData("system", "normal", "default", "fast")]
    public void Unknown_options_are_rejected(string theme, string size, string palette, string motion)
    {
        var p = new UiPreferences { Theme = theme, TextSize = size, Palette = palette, Motion = motion };
        Assert.Equal("UI_INVALID", Assert.Throws<DomainException>(p.Validate).Code);
    }

    [Theory]
    [InlineData(-0.1, 0.3)]
    [InlineData(1.1, 0.3)]
    [InlineData(0.5, 2)]
    public void Volume_must_be_between_0_and_1(double effects, double music)
    {
        var p = new UiPreferences { EffectsVolume = effects, MusicVolume = music };
        Assert.Throws<DomainException>(p.Validate);
    }

    [Fact]
    public void Health_notice_cannot_be_empty_or_too_long()
    {
        Assert.Throws<DomainException>(new UiDefaults { HealthNotice = new LocalizedText(" ") }.Validate);
        Assert.Throws<DomainException>(new UiDefaults { HealthNotice = new LocalizedText(new string('a', 1001)) }.Validate);
    }
}
