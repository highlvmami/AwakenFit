using AwakenFit.Domain;
using AwakenFit.Domain.Combat;

namespace AwakenFit.Tests.Domain;

public sealed class RankPerkTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly List<RankPerk> Perks = RankPerkRules.Defaults();

    [Fact]
    public void Rank_is_E_until_an_exam_is_passed_and_follows_the_highest_passed()
    {
        var passed = new List<(string, DateTimeOffset)> { ("D", T0), ("C", T0.AddDays(10)) };
        Assert.Equal("E", RankPerkRules.RankAt(passed, T0.AddHours(-1)));
        Assert.Equal("D", RankPerkRules.RankAt(passed, T0.AddDays(5)));
        Assert.Equal("C", RankPerkRules.RankAt(passed, T0.AddDays(11)));
    }

    [Fact]
    public void Multiplier_uses_the_rank_of_that_time_and_the_boost_window()
    {
        var passed = new List<(string, DateTimeOffset)> { ("D", T0) }; // D boost = xp
        Assert.Equal(1.0, RankPerkRules.Multiplier(Perks, passed, T0.AddHours(-1), "xp", 2, 24), 6);
        Assert.Equal(1.03 * 2, RankPerkRules.Multiplier(Perks, passed, T0.AddHours(3), "xp", 2, 24), 6);
        Assert.Equal(1.03, RankPerkRules.Multiplier(Perks, passed, T0.AddHours(25), "xp", 2, 24), 6);
        Assert.Equal(1.0, RankPerkRules.Multiplier(Perks, passed, T0.AddHours(3), "gold", 2, 24), 6);
    }

    [Fact]
    public void Active_boost_reports_kind_and_end()
    {
        var passed = new List<(string, DateTimeOffset)> { ("C", T0) }; // C boost = gold
        var boost = RankPerkRules.ActiveBoost(Perks, passed, T0.AddHours(2), 24);
        Assert.Equal("gold", boost!.Value.Kind);
        Assert.Equal(T0.AddHours(24), boost.Value.EndsAt);
        Assert.Null(RankPerkRules.ActiveBoost(Perks, passed, T0.AddHours(30), 24));
    }

    [Fact]
    public void Default_perks_grow_with_rank_and_validate()
    {
        foreach (var p in Perks) p.Validate();
        Assert.True(Perks.Zip(Perks.Skip(1)).All(x => x.First.XpPct <= x.Second.XpPct && x.First.ExtraEntries <= x.Second.ExtraEntries));
        Assert.Equal(3, Perks.Single(p => p.Rank == "S").ExtraEntries);
        new CombatBalance().Validate();
    }

    [Fact]
    public void Invalid_perk_is_refused()
    {
        Assert.Throws<DomainException>(() => (new RankPerk { Rank = "D", BoostKind = "luck" }).Validate());
        Assert.Throws<DomainException>(() => (new RankPerk { Rank = "E" }).Validate());
        Assert.Throws<DomainException>(() => (new RankPerk { Rank = "D", XpPct = 500 }).Validate());
    }

    [Fact]
    public void Season_champion_is_the_top_xp_of_each_rank_and_E_has_none()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid(); var d = Guid.NewGuid();
        var xp = new Dictionary<Guid, long> { [a] = 500, [b] = 900, [c] = 100, [d] = 0 };
        var rank = new Dictionary<Guid, string> { [a] = "C", [b] = "C", [c] = "E", [d] = "B" };
        var w = SeasonChampions.Winners(xp, rank);
        Assert.Equal(b, w["C"]);
        Assert.False(w.ContainsKey("E"));
        Assert.False(w.ContainsKey("B"));
    }
}
