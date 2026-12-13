using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Character;

namespace AwakenFit.Tests.Domain;

public class CharacterDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly CharacterVisualSettings S = new();

    [Fact]
    public void Default_appearance_and_settings_are_valid()
    {
        new CharacterAppearance().Validate();
        S.Validate();
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(1.3)]
    public void Body_proportions_are_bounded(double height)
    {
        var a = new CharacterAppearance { Body = new BodyShape { Height = height } };
        Assert.Equal("CHARACTER_INVALID", Assert.Throws<DomainException>(a.Validate).Code);
    }

    [Fact]
    public void Colours_slots_and_list_sizes_are_checked()
    {
        Assert.Throws<DomainException>(new CharacterAppearance { SkinColor = "red" }.Validate);
        Assert.Throws<DomainException>(new CharacterAppearance { Gender = "robot" }.Validate);
        new CharacterAppearance { Gender = "female" }.Validate();
        Assert.Throws<DomainException>(new CharacterAppearance { Parts = new() { ["wings"] = "x" } }.Validate);
        Assert.Throws<DomainException>(new CharacterAppearance { Colors = new() { ["hair"] = "#000000" } }.Validate);
        Assert.Throws<DomainException>(new CharacterAppearance { Marks = ["a", "b", "c", "d"] }.Validate);
        Assert.Throws<DomainException>(new CharacterAppearance { Accessories = ["a", "a"] }.Validate);
    }

    [Fact]
    public void Rank_follows_level_thresholds()
    {
        Assert.Equal("E", CharacterVisuals.RankFor(1, S));
        Assert.Equal("D", CharacterVisuals.RankFor(10, S));
        Assert.Equal("C", CharacterVisuals.RankFor(34, S));
        Assert.Equal("S", CharacterVisuals.RankFor(99, S));
    }

    [Fact]
    public void Training_shows_on_the_character()
    {
        var stats = new Dictionary<string, int> { ["STR"] = 30, ["END"] = 120, ["AGI"] = 5, ["INT"] = 20, ["WIL"] = 20 };
        var v = CharacterVisuals.Compute(new VisualInput(stats, 22, 10, Now.AddHours(-1), null, Now), S);
        Assert.Equal(0.5, v.Muscle);
        Assert.Equal(1, v.Glow);
        Assert.Equal(0, v.Speed);
        Assert.Equal(0.5, v.EyeGlow);
        Assert.Equal("C", v.Rank);
        Assert.Equal("#3b82f6", v.AuraColor);
        Assert.True(v.Sweat);
        Assert.Equal(CharacterMood.Idle, v.Mood);
    }

    [Fact]
    public void Mood_celebrates_after_a_record_and_tires_with_fatigue()
    {
        var none = new Dictionary<string, int>();
        Assert.Equal(CharacterMood.Celebrate, CharacterVisuals.Compute(new VisualInput(none, 1, 90, null, Now.AddHours(-2), Now), S).Mood);
        Assert.Equal(CharacterMood.Tired, CharacterVisuals.Compute(new VisualInput(none, 1, 90, null, Now.AddDays(-1), Now), S).Mood);
        var old = CharacterVisuals.Compute(new VisualInput(none, 1, 0, Now.AddHours(-5), null, Now), S);
        Assert.Equal(CharacterMood.Idle, old.Mood);
        Assert.False(old.Sweat);
    }

    [Fact]
    public void Unlock_rules()
    {
        var u = new UnlockContext(12, "D", new HashSet<string> { "road-runner" }, 0, new HashSet<string>());
        Assert.True(Unlocks.IsUnlocked(null, u));
        Assert.True(Unlocks.IsUnlocked(new UnlockRule { Kind = UnlockKind.Level, Level = 12 }, u));
        Assert.False(Unlocks.IsUnlocked(new UnlockRule { Kind = UnlockKind.Level, Level = 13 }, u));
        Assert.True(Unlocks.IsUnlocked(new UnlockRule { Kind = UnlockKind.Achievement, Achievement = "road-runner" }, u));
        Assert.False(Unlocks.IsUnlocked(new UnlockRule { Kind = UnlockKind.Rank, Rank = "C" }, u));
        Assert.True(Unlocks.IsUnlocked(new UnlockRule { Kind = UnlockKind.Rank, Rank = "E" }, u));
        Assert.False(Unlocks.IsUnlocked(new UnlockRule { Kind = UnlockKind.Prestige, Prestige = 1 }, u));
        Assert.False(Unlocks.IsUnlocked(new UnlockRule { Kind = UnlockKind.Event, Event = "summer" }, u));
    }

    [Fact]
    public void Part_spec_validation()
    {
        new PartSpec { Name = new LocalizedText("Kısa"), Slot = "hair", Shape = "short" }.Validate();
        Assert.Throws<DomainException>(new PartSpec { Name = new LocalizedText("X"), Slot = "wings", Shape = "x" }.Validate);
        Assert.Throws<DomainException>(new PartSpec { Name = new LocalizedText("X"), Slot = "hair", Shape = "" }.Validate);
        Assert.Throws<DomainException>(new PartSpec { Name = new LocalizedText("X"), Slot = "hair", Shape = "x", Color = "blue" }.Validate);
        Assert.Throws<DomainException>(new PartSpec { Name = new LocalizedText("X"), Slot = "hair", Shape = "x", Unlock = new UnlockRule { Kind = UnlockKind.Rank, Rank = "Z" } }.Validate);
    }

    [Fact]
    public void Looks_are_saved_applied_and_bounded()
    {
        var c = UserCharacter.Create(Guid.NewGuid(), new CharacterAppearance { SkinColor = "#111111" }, Now);
        c.SaveLook(1, "Gym", 3, Now);
        c.SetAppearance(new CharacterAppearance { SkinColor = "#222222" }, Now);
        c.ApplyLook(1, Now);
        Assert.Equal("#111111", c.Appearance.SkinColor);
        Assert.Throws<DomainException>(() => c.SaveLook(4, "x", 3, Now));
        Assert.Throws<DomainException>(() => c.SaveLook(2, " ", 3, Now));
        c.DeleteLook(1, Now);
        Assert.Throws<DomainException>(() => c.ApplyLook(1, Now));
    }

    [Fact]
    public void Visual_settings_validation()
    {
        Assert.Throws<DomainException>(new CharacterVisualSettings { RankLevels = [1, 10, 5, 35, 50, 70] }.Validate);
        Assert.Throws<DomainException>(new CharacterVisualSettings { LookSlots = 2 }.Validate);
        Assert.Throws<DomainException>(new CharacterVisualSettings { SpeedFrom = 60, SpeedFullAt = 60 }.Validate);
    }
}
