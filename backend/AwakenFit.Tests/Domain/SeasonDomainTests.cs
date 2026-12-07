using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Seasons;

namespace AwakenFit.Tests.Domain;

public sealed class SeasonDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private static List<SeasonPassTier> Tiers(int n) => Enumerable.Range(1, n).Select(t => new SeasonPassTier { Tier = t, Reward = new Reward { Gold = t * 10 } }).ToList();

    private static Season MakeSeason(int tiers = 3, Reward? repeat = null)
    {
        var s = Season.Create("winter-26", Now);
        s.Update(new LocalizedText("Kış"), new LocalizedText(""), null, "#38BDF8", Now, Now.AddDays(30), 1000, Tiers(tiers), repeat);
        return s;
    }

    // ------------------------------------------------------------------------------------------------ E4 pass

    [Fact]
    public void Season_xp_turns_into_tiers_and_repeat_steps()
    {
        Assert.Equal((2, 0, 500L), SeasonRules.Progress(2500, 1000, 30));
        Assert.Equal((30, 5, 0L), SeasonRules.Progress(35_000, 1000, 30));
        Assert.Equal((0, 0, 0L), SeasonRules.Progress(-5, 1000, 30));
    }

    [Fact]
    public void Claimable_lists_reached_tiers_once_and_caps_repeats()
    {
        var plain = MakeSeason();
        Assert.Equal(new[] { "tier-1", "tier-2" }, SeasonRules.Claimable(2100, plain, 10, new HashSet<string>()));
        Assert.Equal(new[] { "tier-2" }, SeasonRules.Claimable(2100, plain, 10, new HashSet<string> { "tier-1" }));
        Assert.Equal(3, SeasonRules.Claimable(9000, plain, 10, new HashSet<string>()).Count); // no repeat reward → stops at the last tier

        var repeating = MakeSeason(repeat: new Reward { Gold = 5 });
        var keys = SeasonRules.Claimable(9000, repeating, 4, new HashSet<string>());
        Assert.Equal(3 + 4, keys.Count); // 6 extra steps, capped at 4
        Assert.Contains("repeat-4", keys);
        Assert.DoesNotContain("repeat-5", keys);
    }

    [Fact]
    public void Season_is_validated()
    {
        var s = MakeSeason();
        Assert.Equal("#38bdf8", s.Color);
        var gap = Tiers(3);
        gap[1] = gap[1] with { Tier = 5 };
        Assert.Equal("SEASON_INVALID", Assert.Throws<DomainException>(() =>
            s.Update(new LocalizedText("Kış"), new LocalizedText(""), null, null, Now, Now.AddDays(30), 1000, gap, null)).Code);
        Assert.Throws<DomainException>(() => s.Update(new LocalizedText("Kış"), new LocalizedText(""), null, null, Now, Now.AddDays(400), 1000, Tiers(3), null));
        Assert.Throws<DomainException>(() => s.Update(new LocalizedText("Kış"), new LocalizedText(""), null, "blue", Now, Now.AddDays(10), 1000, Tiers(3), null));
        Assert.Throws<DomainException>(() => Season.Create("Bad Key", Now));
    }

    // ------------------------------------------------------------------------------------------------ F1 events

    [Fact]
    public void Event_is_validated()
    {
        var e = SeasonEvent.Create("new-year", Now);
        e.Update(null, new LocalizedText("Yılbaşı"), new LocalizedText(""), "🎄", "#ef4444", Now, Now.AddDays(10), 1.25,
            [new EventQuestSpec { Key = "runs", Name = new LocalizedText("Koş"), Metric = EventQuestMetric.SportWorkouts, SportKey = "running", Target = 3 }]);
        Assert.True(e.IsRunning(Now.AddDays(1)));
        Assert.False(e.IsRunning(Now.AddDays(11)));
        Assert.Equal("EVENT_INVALID", Assert.Throws<DomainException>(() =>
            e.Update(null, new LocalizedText("Yılbaşı"), new LocalizedText(""), null, null, Now, Now.AddDays(10), 5, [])).Code);
        Assert.Throws<DomainException>(() => e.Update(null, new LocalizedText("Yılbaşı"), new LocalizedText(""), null, null, Now, Now.AddDays(10), 1,
            [new EventQuestSpec { Key = "reps", Name = new LocalizedText("Şınav"), Metric = EventQuestMetric.ExerciseReps, Target = 100 }]));
        Assert.Throws<DomainException>(() => e.Update(null, new LocalizedText("Yılbaşı"), new LocalizedText(""), null, null, Now, Now.AddDays(10), 1,
            [new EventQuestSpec { Key = "a", Name = new LocalizedText("A"), Target = 1 }])); // key too short
    }

    // ------------------------------------------------------------------------------------------------ J5 prestige

    [Fact]
    public void Prestige_resets_the_level_and_keeps_a_history()
    {
        var b = new LevelingBalance();
        var p = UserProgress.Create(Guid.NewGuid(), Now);
        p.SetTotals(Leveling.TotalXpForLevel(12, b), new Dictionary<string, double> { ["STR"] = 40 }, 2, Now);
        p.Allocate(new Dictionary<string, int> { ["STR"] = 5 }, b, Now);
        Assert.Equal("PRESTIGE_LEVEL_LOW", Assert.Throws<DomainException>(() => p.Prestige(20, 10, b, Now)).Code);

        var xp = p.TotalXp;
        Assert.Equal(1, p.Prestige(10, 10, b, Now));
        Assert.Equal((0L, 1, 0), (p.TotalXp, p.PrestigeLevel, p.Allocated.Count));
        Assert.Equal(xp, p.PrestigeXp);
        Assert.Equal(xp, p.LifetimeXp);
        Assert.Equal(40, p.TrainingProgress["STR"]); // training stays
        Assert.Equal(12, p.Prestiges[0].Level);
        Assert.Equal(2, p.FreePoints(b)); // only bonus points remain until new levels come

        Assert.Equal("PRESTIGE_MAX", Assert.Throws<DomainException>(() => p.Prestige(0, 1, b, Now)).Code);
        p.Reset(Now);
        Assert.Equal((0, 0L), (p.PrestigeLevel, p.PrestigeXp));
    }

    [Fact]
    public void Prestige_bonus_applies_to_workouts_after_each_prestige()
    {
        var history = new List<PrestigeRecord> { new(1, 100, 1000, Now), new(2, 100, 1000, Now.AddDays(30)) };
        Assert.Equal(1, PrestigeRules.XpMultiplier(history, Now.AddDays(-1), 0.02));
        Assert.Equal(1.02, PrestigeRules.XpMultiplier(history, Now.AddDays(1), 0.02), 6);
        Assert.Equal(1.04, PrestigeRules.XpMultiplier(history, Now.AddDays(31), 0.02), 6);
    }

    [Fact]
    public void Prestige_titles_unlock()
    {
        var title = new TitleSpec { Name = new LocalizedText("Yeniden Doğan"), Unlock = TitleUnlockKind.Prestige, Value = "1" };
        title.Validate();
        var ctx = new TitleContext([], "E", 1, 0, 0);
        Assert.False(Titles.Unlocked(title, ctx));
        Assert.True(Titles.Unlocked(title, ctx with { Prestige = 1 }));
    }

    [Fact]
    public void Default_settings_are_valid()
    {
        new SeasonSettings().Validate();
        Assert.Equal("SEASONS_INVALID", Assert.Throws<DomainException>(() =>
            new SeasonSettings { Prestige = new PrestigeSettings { XpBonusPerPrestige = 2 } }.Validate()).Code);
    }
}
