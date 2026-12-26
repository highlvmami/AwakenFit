using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Progression;

namespace AwakenFit.Tests.Domain;

public sealed class EconomyDomainTests
{
    private static readonly EconomyBalance B = new();

    private static ItemSpec Equip(string slot, Dictionary<string, int> stats, Dictionary<string, double>? bonuses = null, string? set = null,
        Rarity rarity = Rarity.Common) => new()
    {
        Name = new LocalizedText("X", "X"), Kind = ItemKind.Equipment, Slot = slot, Stats = stats, Bonuses = bonuses ?? new(), Set = set, Rarity = rarity,
    };

    [Fact]
    public void Enhancement_raises_item_stats_by_ten_percent_per_level()
    {
        Assert.Equal(5, Gear.EnhancedStat(5, 0, B));
        Assert.Equal(6, Gear.EnhancedStat(5, 1, B)); // 5.5 rounds up
        Assert.Equal(10, Gear.EnhancedStat(5, 10, B));
        Assert.Equal(-6, Gear.EnhancedStat(-5, 1, B));
        Assert.Equal(24, Gear.EnhancedBonus(12, 10, B));
    }

    [Fact]
    public void Gear_totals_add_items_sets_and_the_pet()
    {
        var set = new SetSpec
        {
            Name = new LocalizedText("S", "S"), Pieces = ["a", "b", "c", "d"],
            Tiers = [new() { Pieces = 2, Bonuses = new() { ["defense"] = 10 } }, new() { Pieces = 4, Stats = new() { ["END"] = 5 } }],
        };
        var items = new List<EquippedItem>
        {
            new("a", Equip("head", new() { ["END"] = 2 }, new() { ["maxHp"] = 20 }, "s"), 0),
            new("b", Equip("torso", new() { ["str"] = 3 }, new() { ["defense"] = 4 }, "s"), 2),
        };
        var pet = new CompanionSpec { Stat = "LUK", PerLevel = 0.5, MaxBonus = 3 };
        var t = Gear.Compute(items, new Dictionary<string, SetSpec> { ["s"] = set }, B, (pet, 10));

        Assert.Equal(2, t.EquipmentStats["END"]);
        Assert.Equal(4, t.EquipmentStats["STR"]); // 3 × 1.2 = 3.6 → 4
        Assert.Equal(20, t.Bonuses["maxHp"]);
        Assert.Equal(4.8 + 10, t.Bonuses["defense"], 3); // enhanced 4 × 1.2 + 2-piece bonus
        Assert.Equal(3, t.CompanionStats["LUK"]); // 10 × 0.5 = 5, capped at 3
        var progress = Assert.Single(t.Sets);
        Assert.Equal(2, progress.Equipped);
        Assert.Equal([2], progress.ActiveTiers);
    }

    [Fact]
    public void Gear_bonuses_show_as_an_equipment_part_of_derived_values()
    {
        var stats = StatMap.Codes.ToDictionary(c => c, _ => 0);
        var plain = DerivedStats.Compute(stats, 1, new DerivedBalance()).Single(d => d.Key == "physicalDamage");
        var armed = DerivedStats.Compute(stats, 1, new DerivedBalance(), new Dictionary<string, double> { ["physicalDamage"] = 12 })
            .Single(d => d.Key == "physicalDamage");
        Assert.Equal(plain.Value + 12, armed.Value);
        Assert.Contains(armed.Parts, p => p.Source == "equipment" && p.Amount == 12);
    }

    [Fact]
    public void Companion_levels_with_xp_earned_after_adoption()
    {
        var lb = new LevelingBalance();
        Assert.Equal(1, Gear.CompanionLevel(5000, 5000, lb));
        Assert.True(Gear.CompanionLevel(50_000, 5000, lb) > 5);
        Assert.Equal(1, Gear.CompanionLevel(100, 5000, lb)); // progress reset never goes below level 1
    }

    [Fact]
    public void Enhancement_costs_and_odds_follow_the_tables()
    {
        var first = Enhancement.Next(0, Rarity.Common, B)!;
        Assert.Equal(1, first.Target);
        Assert.Equal(100, first.Chance);
        Assert.Equal(50, first.Gold);
        var last = Enhancement.Next(9, Rarity.Legendary, B)!;
        Assert.Equal(10, last.Target);
        Assert.Equal(30, last.Chance);
        Assert.Equal((long)Math.Round(50 * 4.0 * 10), last.Gold);
        Assert.Equal(6, last.Stones);
        Assert.Null(Enhancement.Next(10, Rarity.Common, B));
        Assert.True(Enhancement.Succeeds(last, 0.29));
        Assert.False(Enhancement.Succeeds(last, 0.30));
    }

    [Fact]
    public void Luck_favours_rarer_drops_and_odds_add_up()
    {
        var table = new DropTable { Rolls = 1, Entries = [new() { Item = "common", Weight = 90 }, new() { Item = "mythic", Weight = 10 }] };
        Rarity R(string k) => k == "mythic" ? Rarity.Mythic : Rarity.Common;
        var plain = Loot.Chances(table, R, 0, B);
        var lucky = Loot.Chances(table, R, 10, B);
        Assert.Equal(10, plain.Single(o => o.Item == "mythic").Percent);
        Assert.True(lucky.Single(o => o.Item == "mythic").Percent > 10);
        Assert.Equal(100, lucky.Sum(o => o.Percent), 1);
    }

    [Fact]
    public void Opening_is_repeatable_with_the_same_seed_and_stays_in_range()
    {
        var table = new DropTable
        {
            Rolls = 3, GoldMin = 10, GoldMax = 20, DiamondsMin = 1, DiamondsMax = 2,
            Entries = [new() { Item = "a", Weight = 1, Min = 1, Max = 3 }, new() { Item = "b", Weight = 1 }],
        };
        var one = Loot.Open(table, _ => Rarity.Common, 0, B, 42);
        var two = Loot.Open(table, _ => Rarity.Common, 0, B, 42);
        Assert.Equal(one.Gold, two.Gold);
        Assert.Equal(one.Items, two.Items);
        for (var seed = 0; seed < 200; seed++)
        {
            var o = Loot.Open(table, _ => Rarity.Common, 0, B, seed);
            Assert.InRange(o.Gold, 10, 20);
            Assert.InRange(o.Diamonds, 1, 2);
            Assert.InRange(o.Items.Sum(i => i.Quantity), 3, 9);
        }
    }

    [Fact]
    public void Rotation_is_the_same_for_a_day_and_changes_between_days()
    {
        var pool = Enumerable.Range(0, 12).Select(i => ($"o{i}", 10)).ToList();
        var day = new DateOnly(2026, 12, 6);
        var a = Market.Rotation(pool, day, 4);
        Assert.Equal(a, Market.Rotation(pool.AsEnumerable().Reverse().ToList(), day, 4));
        Assert.Equal(4, a.Distinct().Count());
        var other = Enumerable.Range(1, 10).Select(d => string.Join(",", Market.Rotation(pool, day.AddDays(d), 4))).ToHashSet();
        Assert.True(other.Count > 1);
    }

    [Fact]
    public void Prices_apply_rotation_and_charisma_discounts()
    {
        var offer = new OfferSpec { Item = "x", PriceGold = 1000, PriceDiamonds = 10 };
        Assert.Equal(new Market.Price(1000, 10), Market.PriceFor(offer, false, 0, B));
        Assert.Equal(new Market.Price(750, 8), Market.PriceFor(offer, true, 0, B));
        Assert.Equal(new Market.Price(900, 9), Market.PriceFor(offer, false, 10, B));
        Assert.Equal(new Market.Price(2000, 20), Market.PriceFor(offer, false, 0, B with { PriceMultiplier = 2 }));
        Assert.Equal(30, Market.SellPrice(new ItemSpec { Value = 50 }, 2, B)); // 50 × 0.3 = 15 each
    }

    [Fact]
    public void A_shield_saves_the_first_missed_day_in_its_window()
    {
        var d = new DateOnly(2026, 12, 1);
        var active = new HashSet<DateOnly> { d, d.AddDays(2) };
        var saved = Shields.ProtectedDays([(d, d.AddDays(5))], active, new HashSet<DateOnly>(), d.AddDays(10));
        Assert.Equal([d.AddDays(1)], saved);
        // Today is not over yet, so it is never used up.
        Assert.Empty(Shields.ProtectedDays([(d.AddDays(9), d.AddDays(12))], active, new HashSet<DateOnly> { d.AddDays(9) }, d.AddDays(10)));
    }

    [Fact]
    public void Item_specs_are_validated()
    {
        Equip("weapon", new() { ["STR"] = 1 }).Validate();
        Assert.Throws<DomainException>(() => Equip("tail", new()).Validate());
        Assert.Throws<DomainException>(() => new ItemSpec { Name = new("P", "P"), Kind = ItemKind.Consumable }.Validate());
        Assert.Throws<DomainException>(() => new ItemSpec
        {
            Name = new("P", "P"), Kind = ItemKind.Consumable, Effect = new ConsumableEffect { Type = EffectType.XpBoost, Amount = 5, Hours = 2 },
        }.Validate());
        Assert.Throws<DomainException>(() => new ItemSpec { Name = new("C", "C"), Kind = ItemKind.Cosmetic, Slot = "head" }.Validate());
        Assert.Throws<DomainException>(() => new ItemSpec { Name = new("M", "M"), Kind = ItemKind.Material, Stats = new() { ["STR"] = 1 } }.Validate());
        Assert.Throws<DomainException>(() => new OfferSpec { Item = "x" }.Validate()); // no price
        Assert.Throws<DomainException>(() => (B with { EnhanceStones = [1] }).Validate());
    }

    [Fact]
    public void Loadout_forgets_items_that_leave_the_inventory()
    {
        var l = UserLoadout.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var id = Guid.NewGuid();
        l.Equip("weapon", id, false, DateTimeOffset.UtcNow);
        l.Equip("weapon", id, true, DateTimeOffset.UtcNow);
        l.SetCompanion(id, DateTimeOffset.UtcNow);
        Assert.True(l.Uses(id));
        l.Forget(id, DateTimeOffset.UtcNow);
        Assert.False(l.Uses(id));
        Assert.Empty(l.Equipped);
    }
}
