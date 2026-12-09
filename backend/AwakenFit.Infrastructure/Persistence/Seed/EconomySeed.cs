using System.Text.Json;
using System.Text.Json.Nodes;
using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Character;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Persistence.Seed;

/// <summary>
/// Starter Stage 7 content: item looks, items, sets and market offers. Only missing keys are added, so admin edits survive.
/// Chest rewards are added to untouched starter quests, achievements and chains.
/// </summary>
public static class EconomySeed
{
    private static LocalizedText T(string tr, string en) => new(tr, en);

    private static Dictionary<string, int> S(params (string K, int V)[] v) => v.ToDictionary(x => x.K, x => x.V);
    private static Dictionary<string, double> B(params (string K, double V)[] v) => v.ToDictionary(x => x.K, x => x.V);

    /// <summary>Looks that only items show (weapons, pendant). Armour reuses the Stage 6 clothing parts with a colour.</summary>
    private static readonly (string Key, string Slot, string Tr, string En, string Shape, string Color, string? Color2)[] Looks =
    [
        ("weapon-sword-wood", PartSlots.Weapon, "Tahta kılıç", "Wooden sword", "sword", "#a16207", null),
        ("weapon-sword-iron", PartSlots.Weapon, "Demir kılıç", "Iron sword", "sword", "#cbd5e1", "#475569"),
        ("weapon-dagger", PartSlots.Weapon, "Hançer", "Dagger", "dagger", "#94a3b8", "#1e293b"),
        ("weapon-staff", PartSlots.Weapon, "Asa", "Staff", "staff", "#78350f", "#38bdf8"),
        ("weapon-sword-shadow", PartSlots.Weapon, "Gölge kılıcı", "Shadow blade", "sword", "#1e1b4b", "#a855f7"),
        ("weapon-greatsword", PartSlots.Weapon, "Büyük kılıç", "Greatsword", "greatsword", "#0f172a", "#ef4444"),
        ("weapon-sword-gold", PartSlots.Weapon, "Altın kılıç", "Golden sword", "sword", "#facc15", "#a16207"),
        ("weapon-axe", PartSlots.Weapon, "Balta", "Axe", "axe", "#64748b", "#78350f"),
        ("weapon-axe-blood", PartSlots.Weapon, "Kan baltası", "Blood axe", "axe", "#7f1d1d", "#0f172a"),
        ("weapon-dagger-venom", PartSlots.Weapon, "Zehirli hançer", "Venom dagger", "dagger", "#16a34a", "#052e16"),
        ("weapon-staff-frost", PartSlots.Weapon, "Buz asası", "Frost staff", "staff", "#bae6fd", "#0ea5e9"),
        ("weapon-greatsword-sun", PartSlots.Weapon, "Güneş kılıcı", "Sun greatsword", "greatsword", "#fde047", "#ea580c"),
        ("necklace-pendant", PartSlots.Necklace, "Kolye ucu", "Pendant", "pendant", "#38bdf8", "#e5e7eb"),
    ];

    private static ItemSpec Gear(string tr, string en, Rarity r, string icon, string slot, Dictionary<string, int> stats,
        Dictionary<string, double> bonuses, long value, string? look = null, string? color = null, string? set = null, int level = 1) => new()
    {
        Name = T(tr, en), Kind = ItemKind.Equipment, Rarity = r, Icon = icon, Slot = slot, Stats = stats, Bonuses = bonuses, Value = value,
        Look = look is null ? null : new ItemLook { Part = look, Color = color }, Set = set, MinLevel = level,
    };

    private static ItemSpec Cosmetic(string tr, string en, Rarity r, string icon, string slot, string look, string? color, long value) => new()
    {
        Name = T(tr, en), Kind = ItemKind.Cosmetic, Rarity = r, Icon = icon, Slot = slot, Value = value,
        Look = new ItemLook { Part = look, Color = color },
    };

    private static ItemSpec Potion(string tr, string en, string dtr, string den, Rarity r, string icon, EffectType type, double amount, double hours,
        long value, int level = 1) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Kind = ItemKind.Consumable, Rarity = r, Icon = icon, Value = value, MinLevel = level,
        Effect = new ConsumableEffect { Type = type, Amount = amount, Hours = hours },
    };

    private static ItemSpec Pet(string tr, string en, Rarity r, string icon, string shape, string color, string stat, double perLevel, int max, long value) => new()
    {
        Name = T(tr, en), Kind = ItemKind.Companion, Rarity = r, Icon = icon, Value = value, Sellable = false,
        Description = T("Seninle birlikte seviye atlar.", "Levels up with you."),
        Companion = new CompanionSpec { Shape = shape, Color = color, Stat = stat, PerLevel = perLevel, MaxBonus = max },
    };

    private static DropEntry D(string item, int weight, int min = 1, int max = 1) => new() { Item = item, Weight = weight, Min = min, Max = max };

    private static ItemSpec Chest(string tr, string en, Rarity r, string icon, long value, DropTable drops) => new()
    {
        Name = T(tr, en), Description = T("Aç ve ne çıkacağını gör. Düşme oranları sandık ekranında yazar.", "Open it to see what is inside. Odds are shown on the chest."),
        Kind = ItemKind.Chest, Rarity = r, Icon = icon, Value = value, Drops = drops,
    };

    private static readonly (string Key, ItemSpec Spec)[] Items =
    [
        // materials and consumables (C3, J4)
        ("mat-stone", new ItemSpec { Name = T("Güçlendirme taşı", "Enhancement stone"), Description = T("Ekipmanı güçlendirmek için.", "Used to enhance gear."),
            Kind = ItemKind.Material, Rarity = Rarity.Common, Icon = "🔹", Value = 20 }),
        ("potion-xp-small", Potion("Küçük XP iksiri", "Small XP potion", "4 saat boyunca antrenman XP'si %25 artar.", "+25 % workout XP for 4 hours.",
            Rarity.Rare, "🧪", EffectType.XpBoost, 1.25, 4, 60)),
        ("potion-xp", Potion("XP iksiri", "XP potion", "6 saat boyunca antrenman XP'si %50 artar.", "+50 % workout XP for 6 hours.",
            Rarity.Epic, "⚗️", EffectType.XpBoost, 1.5, 6, 150, level: 5)),
        ("shield-streak", Potion("Seri kalkanı", "Streak shield", "Dünden itibaren 3 gün içinde kaçırdığın ilk günü korur.",
            "Saves the first missed day from yesterday to 3 days ahead.", Rarity.Rare, "🛡️", EffectType.StreakShield, 0, 72, 120)),
        ("tonic-recovery", Potion("Toparlanma tonu", "Recovery tonic", "Kaslardaki yorgunluğun %40'ını alır.", "Removes 40 % of muscle fatigue.",
            Rarity.Common, "🍵", EffectType.FatigueRelief, 0.4, 0, 40)),
        ("potion-hp", Potion("Can iksiri", "Health potion", "Savaşta 100 HP yeniler.", "Restores 100 HP in battle.",
            Rarity.Common, "❤️", EffectType.HpPotion, 100, 0, 25)),
        ("potion-mp", Potion("Mana iksiri", "Mana potion", "Savaşta 50 MP yeniler.", "Restores 50 MP in battle.",
            Rarity.Common, "💙", EffectType.MpPotion, 50, 0, 25)),

        // trainee set (K3, common)
        ("trainee-band", Gear("Çırak bandanası", "Trainee headband", Rarity.Common, "🎽", EquipSlots.Head, S(("END", 1)), B(("maxHp", 10)), 40,
            "head-headband", "#64748b", "set-trainee")),
        ("trainee-shirt", Gear("Çırak tişörtü", "Trainee shirt", Rarity.Common, "👕", EquipSlots.Torso, S(("STR", 1), ("END", 1)), B(("defense", 2)), 50,
            "torso-tshirt", "#475569", "set-trainee")),
        ("trainee-wraps", Gear("Çırak bandajı", "Trainee wraps", Rarity.Common, "🤲", EquipSlots.Hands, S(("STR", 1)), B(("physicalDamage", 2)), 40,
            "hands-wraps", "#cbd5e1", "set-trainee")),
        ("trainee-shoes", Gear("Çırak ayakkabısı", "Trainee shoes", Rarity.Common, "👟", EquipSlots.Feet, S(("AGI", 1)), B(("dodgeRate", 0.5)), 40,
            "feet-sneakers", "#94a3b8", "set-trainee")),

        // knight set (epic, level 10)
        ("knight-helm", Gear("Şövalye miğferi", "Knight helm", Rarity.Epic, "⛑️", EquipSlots.Head, S(("END", 3)), B(("defense", 6), ("maxHp", 40)), 500,
            "head-helmet", "#94a3b8", "set-knight", 10)),
        ("knight-plate", Gear("Şövalye zırhı", "Knight plate", Rarity.Epic, "🛡️", EquipSlots.Torso, S(("END", 4), ("STR", 2)), B(("defense", 10), ("maxHp", 60)), 700,
            "torso-armor", "#94a3b8", "set-knight", 10)),
        ("knight-gauntlets", Gear("Şövalye eldiveni", "Knight gauntlets", Rarity.Epic, "🧤", EquipSlots.Hands, S(("STR", 3)), B(("defense", 4), ("physicalDamage", 4)), 500,
            "hands-gauntlets", "#94a3b8", "set-knight", 10)),
        ("knight-greaves", Gear("Şövalye dizliği", "Knight greaves", Rarity.Epic, "🦿", EquipSlots.Legs, S(("END", 3)), B(("defense", 6)), 500,
            "legs-greaves", "#94a3b8", "set-knight", 10)),

        // shadow set (legendary, level 25)
        ("shadow-hood", Gear("Gölge kapüşonu", "Shadow hood", Rarity.Legendary, "🥷", EquipSlots.Head, S(("AGI", 4), ("PRE", 2)), B(("critChance", 2)), 1500,
            "head-hood", "#0b0b14", "set-shadow", 25)),
        ("shadow-cloak", Gear("Gölge pelerini", "Shadow cloak", Rarity.Legendary, "🦇", EquipSlots.Torso, S(("AGI", 5), ("STR", 3)), B(("dodgeRate", 3), ("defense", 8)), 2000,
            "torso-cloak", "#0b0b14", "set-shadow", 25)),
        ("shadow-gloves", Gear("Gölge eldiveni", "Shadow gloves", Rarity.Legendary, "🧤", EquipSlots.Hands, S(("PRE", 4)), B(("critDamage", 10)), 1500,
            "hands-gloves", "#1e1b4b", "set-shadow", 25)),
        ("shadow-boots", Gear("Gölge çizmesi", "Shadow boots", Rarity.Legendary, "🥾", EquipSlots.Feet, S(("AGI", 4)), B(("attackSpeed", 0.05), ("dodgeRate", 2)), 1500,
            "feet-boots", "#0b0b14", "set-shadow", 25)),

        // weapons
        ("gear-wooden-sword", Gear("Tahta kılıç", "Wooden sword", Rarity.Common, "🗡️", EquipSlots.Weapon, S(("STR", 1)), B(("physicalDamage", 5)), 40, "weapon-sword-wood")),
        ("gear-iron-sword", Gear("Demir kılıç", "Iron sword", Rarity.Rare, "⚔️", EquipSlots.Weapon, S(("STR", 2)), B(("physicalDamage", 12), ("critChance", 1)), 220,
            "weapon-sword-iron", level: 5)),
        ("gear-hunter-dagger", Gear("Avcı hançeri", "Hunter's dagger", Rarity.Rare, "🔪", EquipSlots.Weapon, S(("AGI", 2), ("PRE", 1)), B(("physicalDamage", 8), ("critChance", 2)), 220,
            "weapon-dagger", level: 5)),
        ("gear-war-axe", Gear("Savaş baltası", "War axe", Rarity.Epic, "🪓", EquipSlots.Weapon, S(("STR", 4)), B(("physicalDamage", 22), ("critDamage", 8)), 600,
            "weapon-axe", level: 10)),
        ("gear-sage-staff", Gear("Bilge asası", "Sage staff", Rarity.Epic, "🪄", EquipSlots.Weapon, S(("INT", 4), ("WIL", 2)), B(("skillDamage", 20), ("maxMp", 30)), 600,
            "weapon-staff", level: 10)),
        ("gear-shadow-blade", Gear("Gölge kılıcı", "Shadow blade", Rarity.Legendary, "🌑", EquipSlots.Weapon, S(("STR", 5), ("AGI", 3)), B(("physicalDamage", 35), ("critDamage", 15)), 2500,
            "weapon-sword-shadow", level: 25)),
        ("gear-monarch-sword", Gear("Hükümdarın kılıcı", "Monarch's greatsword", Rarity.Mythic, "👑", EquipSlots.Weapon,
            S(("STR", 8), ("AGI", 5), ("LUK", 3)), B(("physicalDamage", 60), ("critChance", 5), ("critDamage", 25)), 8000, "weapon-greatsword", level: 30)),

        // accessories
        ("ring-luck", Gear("Şans yüzüğü", "Ring of luck", Rarity.Rare, "💍", EquipSlots.Ring, S(("LUK", 3)), B(("lootChance", 2)), 250, level: 5)),
        ("ring-power", Gear("Güç yüzüğü", "Ring of power", Rarity.Epic, "💍", EquipSlots.Ring, S(("STR", 3)), B(("physicalDamage", 5)), 600, level: 10)),
        ("necklace-sage", Gear("Bilge kolyesi", "Sage's pendant", Rarity.Rare, "📿", EquipSlots.Necklace, S(("INT", 2), ("WIL", 2)), B(("mpRegen", 1)), 300, "necklace-pendant")),
        ("gear-wind-shoes", Gear("Rüzgar ayakkabısı", "Wind runners", Rarity.Rare, "👟", EquipSlots.Feet, S(("AGI", 3), ("END", 1)), B(("dodgeRate", 1)), 280,
            "feet-sneakers", "#f97316")),

        // cosmetics (C4)
        ("cos-crimson-coat", Cosmetic("Kızıl ceket", "Crimson coat", Rarity.Epic, "🧥", EquipSlots.Torso, "torso-jacket", "#991b1b", 300)),
        ("cos-white-hood", Cosmetic("Beyaz kapüşon", "White hood", Rarity.Rare, "🤍", EquipSlots.Head, "head-hood", "#f1f5f9", 120)),
        ("cos-red-joggers", Cosmetic("Kırmızı eşofman", "Red joggers", Rarity.Common, "👖", EquipSlots.Legs, "legs-joggers", "#b91c1c", 60)),
        ("cos-golden-blade", Cosmetic("Altın kılıç görünümü", "Golden blade look", Rarity.Legendary, "✨", EquipSlots.Weapon, "weapon-sword-gold", null, 800)),

        // companions (C5)
        ("pet-slime", Pet("Jöle", "Slime", Rarity.Common, "🟢", "slime", "#22c55e", "LUK", 0.15, 6, 100)),
        ("pet-owl", Pet("Bilge baykuş", "Wise owl", Rarity.Rare, "🦉", "owl", "#a16207", "INT", 0.2, 8, 400)),
        ("pet-cat", Pet("Kara kedi", "Black cat", Rarity.Rare, "🐈‍⬛", "cat", "#111827", "AGI", 0.2, 8, 400)),
        ("pet-wolf", Pet("Gölge kurdu", "Shadow wolf", Rarity.Epic, "🐺", "wolf", "#334155", "STR", 0.2, 10, 900)),
        ("pet-drake", Pet("Yavru ejder", "Baby drake", Rarity.Legendary, "🐉", "drake", "#dc2626", "END", 0.25, 12, 2000)),

        // Stage 15 content: berserker set, more weapons, accessories, potions and companions.
        ("berserk-helm", Gear("Berserker miğferi", "Berserker helm", Rarity.Epic, "🪖", EquipSlots.Head, S(("STR", 3), ("END", 1)), B(("physicalDamage", 6), ("maxHp", 30)), 650,
            "head-helmet", "#7f1d1d", "set-berserker", 15)),
        ("berserk-plate", Gear("Berserker zırhı", "Berserker plate", Rarity.Epic, "🩸", EquipSlots.Torso, S(("STR", 4), ("END", 2)), B(("physicalDamage", 10), ("maxHp", 50)), 900,
            "torso-armor", "#7f1d1d", "set-berserker", 15)),
        ("berserk-gauntlets", Gear("Berserker eldiveni", "Berserker gauntlets", Rarity.Epic, "🧤", EquipSlots.Hands, S(("STR", 3)), B(("critDamage", 8), ("physicalDamage", 5)), 650,
            "hands-gauntlets", "#991b1b", "set-berserker", 15)),
        ("berserk-greaves", Gear("Berserker dizliği", "Berserker greaves", Rarity.Epic, "🦵", EquipSlots.Legs, S(("END", 3), ("STR", 1)), B(("defense", 5), ("maxHp", 30)), 650,
            "legs-greaves", "#991b1b", "set-berserker", 15)),
        ("gear-blood-axe", Gear("Kan baltası", "Blood axe", Rarity.Epic, "🪓", EquipSlots.Weapon, S(("STR", 5)), B(("physicalDamage", 28), ("critDamage", 12)), 1100,
            "weapon-axe-blood", level: 15)),
        ("gear-venom-dagger", Gear("Zehirli hançer", "Venom dagger", Rarity.Epic, "🗡️", EquipSlots.Weapon, S(("AGI", 4), ("PRE", 3)), B(("physicalDamage", 18), ("critChance", 6)), 1100,
            "weapon-dagger-venom", level: 15)),
        ("gear-frost-staff", Gear("Buz asası", "Frost staff", Rarity.Epic, "❄️", EquipSlots.Weapon, S(("INT", 5), ("WIL", 3)), B(("skillDamage", 30), ("maxMp", 40)), 1100,
            "weapon-staff-frost", level: 15)),
        ("gear-sun-blade", Gear("Güneş kılıcı", "Sun greatsword", Rarity.Mythic, "☀️", EquipSlots.Weapon, S(("STR", 7), ("WIL", 4), ("LUK", 2)),
            B(("physicalDamage", 55), ("critChance", 4), ("critDamage", 20)), 6000, "weapon-greatsword-sun", level: 35)),
        ("ring-focus", Gear("Odak yüzüğü", "Ring of focus", Rarity.Epic, "💍", EquipSlots.Ring, S(("PRE", 3), ("WIL", 2)), B(("critChance", 3)), 700, level: 12)),
        ("ring-vitality", Gear("Dayanıklılık yüzüğü", "Ring of vitality", Rarity.Rare, "💍", EquipSlots.Ring, S(("END", 3)), B(("maxHp", 40)), 320, level: 8)),
        ("necklace-warrior", Gear("Savaşçı kolyesi", "Warrior's pendant", Rarity.Epic, "📿", EquipSlots.Necklace, S(("STR", 2), ("END", 2)), B(("defense", 4), ("physicalDamage", 4)), 700,
            "necklace-pendant", "#ef4444", level: 12)),
        ("potion-xp-large", Potion("Büyük XP iksiri", "Large XP potion", "12 saat boyunca antrenman XP'si %75 artar.", "+75 % workout XP for 12 hours.",
            Rarity.Legendary, "🍷", EffectType.XpBoost, 1.75, 12, 400, level: 15)),
        ("potion-hp-large", Potion("Büyük can iksiri", "Large health potion", "Savaşta 250 HP yeniler.", "Restores 250 HP in battle.",
            Rarity.Rare, "❤️‍🔥", EffectType.HpPotion, 250, 0, 80, level: 10)),
        ("potion-mp-large", Potion("Büyük mana iksiri", "Large mana potion", "Savaşta 120 MP yeniler.", "Restores 120 MP in battle.",
            Rarity.Rare, "💠", EffectType.MpPotion, 120, 0, 80, level: 10)),
        ("pet-ember-cat", Pet("Közkedi", "Ember cat", Rarity.Epic, "🔥", "cat", "#f97316", "STR", 0.2, 10, 1000)),
        ("pet-frost-owl", Pet("Buz baykuşu", "Frost owl", Rarity.Epic, "🦉", "owl", "#7dd3fc", "WIL", 0.2, 10, 1000)),
        ("pet-golden-slime", Pet("Altın jöle", "Golden slime", Rarity.Legendary, "🟡", "slime", "#facc15", "LUK", 0.25, 12, 1800)),

        // chests (C2)
        ("chest-wooden", Chest("Tahta sandık", "Wooden chest", Rarity.Common, "📦", 50, new DropTable
        {
            Rolls = 1, GoldMin = 20, GoldMax = 60,
            Entries = [D("mat-stone", 40, 1, 2), D("tonic-recovery", 20), D("potion-hp", 20, 1, 2), D("potion-mp", 15), D("potion-xp-small", 10),
                D("trainee-band", 6), D("trainee-shirt", 6), D("trainee-wraps", 6), D("trainee-shoes", 6), D("gear-wooden-sword", 6),
                D("shield-streak", 4), D("gear-iron-sword", 2), D("ring-luck", 1)],
        })),
        ("chest-iron", Chest("Demir sandık", "Iron chest", Rarity.Rare, "🧰", 150, new DropTable
        {
            Rolls = 2, GoldMin = 60, GoldMax = 150, DiamondsMin = 0, DiamondsMax = 2,
            Entries = [D("mat-stone", 30, 2, 3), D("potion-xp-small", 15), D("shield-streak", 10), D("tonic-recovery", 10, 1, 2),
                D("gear-iron-sword", 8), D("gear-hunter-dagger", 8), D("gear-wind-shoes", 6), D("necklace-sage", 6), D("ring-luck", 6),
                D("gear-war-axe", 3), D("knight-helm", 2), D("pet-slime", 2), D("cos-white-hood", 3)],
        })),
        ("chest-golden", Chest("Altın sandık", "Golden chest", Rarity.Epic, "🎁", 400, new DropTable
        {
            Rolls = 3, GoldMin = 150, GoldMax = 400, DiamondsMin = 2, DiamondsMax = 6,
            Entries = [D("mat-stone", 25, 3, 5), D("potion-xp", 15), D("shield-streak", 10), D("gear-war-axe", 8), D("gear-sage-staff", 8),
                D("knight-helm", 6), D("knight-plate", 5), D("knight-gauntlets", 6), D("knight-greaves", 6), D("ring-power", 5),
                D("pet-owl", 3), D("pet-cat", 3), D("cos-crimson-coat", 4), D("shadow-hood", 2), D("gear-shadow-blade", 1), D("gear-monarch-sword", 1),
                D("berserk-helm", 3), D("berserk-plate", 3), D("berserk-gauntlets", 3), D("berserk-greaves", 3), D("gear-blood-axe", 2), D("gear-venom-dagger", 2),
                D("gear-frost-staff", 2), D("ring-focus", 3), D("pet-ember-cat", 1), D("pet-frost-owl", 1), D("potion-hp-large", 6), D("potion-mp-large", 6)],
        })),
    ];

    private static readonly (string Key, SetSpec Spec)[] Sets =
    [
        ("set-trainee", new SetSpec
        {
            Name = T("Çırak seti", "Trainee set"), Pieces = ["trainee-band", "trainee-shirt", "trainee-wraps", "trainee-shoes"],
            Tiers = [new() { Pieces = 2, Bonuses = B(("maxHp", 20)) }, new() { Pieces = 4, Stats = S(("STR", 2), ("END", 2)) }],
        }),
        ("set-knight", new SetSpec
        {
            Name = T("Şövalye seti", "Knight set"), Pieces = ["knight-helm", "knight-plate", "knight-gauntlets", "knight-greaves"],
            Tiers = [new() { Pieces = 2, Bonuses = B(("defense", 10)) }, new() { Pieces = 4, Stats = S(("END", 5)), Bonuses = B(("damageReduction", 3)) }],
        }),
        ("set-berserker", new SetSpec
        {
            Name = T("Berserker seti", "Berserker set"), Pieces = ["berserk-helm", "berserk-plate", "berserk-gauntlets", "berserk-greaves"],
            Tiers = [new() { Pieces = 2, Bonuses = B(("physicalDamage", 8)) }, new() { Pieces = 4, Stats = S(("STR", 6)), Bonuses = B(("critDamage", 15), ("maxHp", 60)) }],
        }),
        ("set-shadow", new SetSpec
        {
            Name = T("Gölge seti", "Shadow set"), Pieces = ["shadow-hood", "shadow-cloak", "shadow-gloves", "shadow-boots"],
            Tiers = [new() { Pieces = 2, Stats = S(("AGI", 4)), Bonuses = B(("dodgeRate", 2)) }, new() { Pieces = 4, Stats = S(("STR", 5)), Bonuses = B(("critChance", 5)) }],
        }),
    ];

    private static OfferSpec O(string item, string category, long gold, long diamonds = 0, OfferKind kind = OfferKind.Permanent, int weight = 10,
        int level = 1, int quantity = 1, int limit = 0) => new()
    {
        Item = item, Category = category, PriceGold = gold, PriceDiamonds = diamonds, Kind = kind, Weight = weight, MinLevel = level,
        Quantity = quantity, DailyLimit = limit,
    };

    private static readonly (string Key, OfferSpec Spec)[] Offers =
    [
        ("offer-stone", O("mat-stone", "material", 40)),
        ("offer-stone-pack", O("mat-stone", "material", 180, quantity: 5)),
        ("offer-tonic", O("tonic-recovery", "potion", 60)),
        ("offer-potion-hp", O("potion-hp", "potion", 40)),
        ("offer-potion-mp", O("potion-mp", "potion", 40)),
        ("offer-xp-small", O("potion-xp-small", "potion", 120, limit: 3)),
        ("offer-shield", O("shield-streak", "potion", 200, limit: 1)),
        ("offer-chest-wooden", O("chest-wooden", "chest", 150)),
        ("offer-chest-iron", O("chest-iron", "chest", 400, level: 3)),
        ("offer-chest-golden", O("chest-golden", "chest", 0, 15, level: 5)),
        ("offer-trainee-band", O("trainee-band", "gear", 100)),
        ("offer-trainee-shirt", O("trainee-shirt", "gear", 120)),
        ("offer-trainee-wraps", O("trainee-wraps", "gear", 100)),
        ("offer-trainee-shoes", O("trainee-shoes", "gear", 100)),
        ("offer-wooden-sword", O("gear-wooden-sword", "gear", 80)),
        ("offer-iron-sword", O("gear-iron-sword", "gear", 450, level: 5)),
        ("offer-hunter-dagger", O("gear-hunter-dagger", "gear", 450, level: 5)),
        ("offer-ring-luck", O("ring-luck", "gear", 600, level: 5)),
        ("offer-knight-helm", O("knight-helm", "gear", 1500, level: 10)),
        ("offer-knight-plate", O("knight-plate", "gear", 2000, level: 10)),
        ("offer-knight-gauntlets", O("knight-gauntlets", "gear", 1500, level: 10)),
        ("offer-knight-greaves", O("knight-greaves", "gear", 1500, level: 10)),
        ("offer-white-hood", O("cos-white-hood", "cosmetic", 300)),
        ("offer-red-joggers", O("cos-red-joggers", "cosmetic", 150)),
        ("offer-pet-slime", O("pet-slime", "companion", 300)),
        ("offer-pet-owl", O("pet-owl", "companion", 1200, level: 5)),
        ("offer-pet-cat", O("pet-cat", "companion", 1200, level: 5)),
        // E2 daily rotation pool
        ("rot-xp-potion", O("potion-xp", "potion", 350, kind: OfferKind.Rotation, weight: 20)),
        ("rot-war-axe", O("gear-war-axe", "gear", 1800, kind: OfferKind.Rotation, weight: 10, level: 10)),
        ("rot-sage-staff", O("gear-sage-staff", "gear", 1800, kind: OfferKind.Rotation, weight: 10, level: 10)),
        ("rot-ring-power", O("ring-power", "gear", 1800, kind: OfferKind.Rotation, weight: 10, level: 10)),
        ("rot-necklace-sage", O("necklace-sage", "gear", 900, kind: OfferKind.Rotation, weight: 15)),
        ("rot-wind-shoes", O("gear-wind-shoes", "gear", 700, kind: OfferKind.Rotation, weight: 15)),
        ("rot-crimson-coat", O("cos-crimson-coat", "cosmetic", 800, kind: OfferKind.Rotation, weight: 12)),
        ("rot-golden-blade", O("cos-golden-blade", "cosmetic", 0, 40, kind: OfferKind.Rotation, weight: 6)),
        ("rot-pet-wolf", O("pet-wolf", "companion", 0, 25, kind: OfferKind.Rotation, weight: 6, level: 10)),
        ("rot-pet-drake", O("pet-drake", "companion", 0, 60, kind: OfferKind.Rotation, weight: 3, level: 20)),
        ("rot-shadow-hood", O("shadow-hood", "gear", 0, 30, kind: OfferKind.Rotation, weight: 4, level: 25)),
        ("rot-shadow-cloak", O("shadow-cloak", "gear", 0, 40, kind: OfferKind.Rotation, weight: 4, level: 25)),
        ("rot-shadow-gloves", O("shadow-gloves", "gear", 0, 30, kind: OfferKind.Rotation, weight: 4, level: 25)),
        ("rot-shadow-boots", O("shadow-boots", "gear", 0, 30, kind: OfferKind.Rotation, weight: 4, level: 25)),
        ("rot-shadow-blade", O("gear-shadow-blade", "gear", 0, 80, kind: OfferKind.Rotation, weight: 3, level: 25)),
        ("rot-chest-golden", O("chest-golden", "chest", 2500, kind: OfferKind.Rotation, weight: 8, level: 5)),
        // Stage 15 content
        ("offer-xp-large", O("potion-xp-large", "potion", 0, 12, limit: 1, level: 15)),
        ("offer-potion-hp-large", O("potion-hp-large", "potion", 120, level: 10)),
        ("offer-potion-mp-large", O("potion-mp-large", "potion", 120, level: 10)),
        ("offer-ring-vitality", O("ring-vitality", "gear", 800, level: 8)),
        ("rot-berserk-helm", O("berserk-helm", "gear", 2200, kind: OfferKind.Rotation, weight: 8, level: 15)),
        ("rot-berserk-plate", O("berserk-plate", "gear", 3000, kind: OfferKind.Rotation, weight: 8, level: 15)),
        ("rot-berserk-gauntlets", O("berserk-gauntlets", "gear", 2200, kind: OfferKind.Rotation, weight: 8, level: 15)),
        ("rot-berserk-greaves", O("berserk-greaves", "gear", 2200, kind: OfferKind.Rotation, weight: 8, level: 15)),
        ("rot-blood-axe", O("gear-blood-axe", "gear", 3500, kind: OfferKind.Rotation, weight: 6, level: 15)),
        ("rot-venom-dagger", O("gear-venom-dagger", "gear", 3500, kind: OfferKind.Rotation, weight: 6, level: 15)),
        ("rot-frost-staff", O("gear-frost-staff", "gear", 3500, kind: OfferKind.Rotation, weight: 6, level: 15)),
        ("rot-ring-focus", O("ring-focus", "gear", 2000, kind: OfferKind.Rotation, weight: 8, level: 12)),
        ("rot-necklace-warrior", O("necklace-warrior", "gear", 2000, kind: OfferKind.Rotation, weight: 8, level: 12)),
        ("rot-pet-ember-cat", O("pet-ember-cat", "companion", 0, 30, kind: OfferKind.Rotation, weight: 5, level: 12)),
        ("rot-pet-frost-owl", O("pet-frost-owl", "companion", 0, 30, kind: OfferKind.Rotation, weight: 5, level: 12)),
        ("rot-pet-golden-slime", O("pet-golden-slime", "companion", 0, 55, kind: OfferKind.Rotation, weight: 3, level: 20)),
        ("rot-sun-blade", O("gear-sun-blade", "gear", 0, 150, kind: OfferKind.Rotation, weight: 2, level: 35)),
    ];

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var existing = (await db.ContentDefinitions.AsNoTracking().Select(c => c.Type + "|" + c.Key).ToListAsync(ct)).ToHashSet();
        var now = DateTimeOffset.UtcNow;
        var order = 1000;
        void Add(string type, string key, object spec)
        {
            order += 10;
            if (existing.Contains(type + "|" + key)) return;
            var json = ContentService.Validate(type, JsonSerializer.SerializeToNode(spec, spec.GetType(), ContentService.Json));
            db.ContentDefinitions.Add(ContentDefinition.Create(type, key, json, true, order, now));
        }

        foreach (var l in Looks)
            Add(ContentTypes.Part, l.Key, new PartSpec
            {
                Name = T(l.Tr, l.En), Slot = l.Slot, Shape = l.Shape, Color = l.Color, Color2 = l.Color2, ItemOnly = true,
            });
        order = 0;
        foreach (var (key, spec) in Items) Add(ContentTypes.Item, key, spec);
        foreach (var (key, spec) in Sets) Add(ContentTypes.Set, key, spec);
        foreach (var (key, spec) in Offers) Add(ContentTypes.Offer, key, spec);
        await db.SaveChangesAsync(ct);
        await AddChestRewardsAsync(db, ct);
    }

    /// <summary>
    /// Weekly quests give a wooden chest, achievement tiers wooden / iron / golden chests and chains stones and a final golden
    /// chest. Only starter rows nobody edited are touched (UpdatedAt == CreatedAt), and only once.
    /// </summary>
    private static async Task AddChestRewardsAsync(AppDbContext db, CancellationToken ct)
    {
        var rows = await db.ContentDefinitions
            .Where(c => (c.Type == ContentTypes.Quest || c.Type == ContentTypes.Achievement || c.Type == ContentTypes.Chain) && c.UpdatedAt == c.CreatedAt)
            .ToListAsync(ct);
        foreach (var row in rows)
        {
            var node = JsonNode.Parse(row.Json)!.AsObject();
            var changed = false;
            void Give(JsonNode? reward, string item, int count)
            {
                if (reward is not JsonObject r) return;
                if (r["items"] is JsonObject items && items.Count > 0) return;
                r["items"] = new JsonObject { [item] = count };
                changed = true;
            }
            switch (row.Type)
            {
                case ContentTypes.Quest when (string?)node["kind"] == "Weekly":
                    Give(node["reward"], "chest-wooden", 1);
                    break;
                case ContentTypes.Achievement when node["tiers"] is JsonArray tiers:
                    foreach (var t in tiers)
                        Give(t?["reward"], (string?)t?["tier"] switch { "Gold" => "chest-golden", "Silver" => "chest-iron", _ => "chest-wooden" }, 1);
                    break;
                case ContentTypes.Chain when node["steps"] is JsonArray steps:
                    for (var i = 0; i < steps.Count; i++)
                        if (i == steps.Count - 1) Give(steps[i]?["reward"], "chest-golden", 1);
                        else Give(steps[i]?["reward"], "mat-stone", 2);
                    break;
            }
            if (!changed) continue;
            var json = ContentService.Validate(row.Type, node);
            row.Update(json, row.IsActive, row.SortOrder, row.CreatedAt);
        }
        await db.SaveChangesAsync(ct);
    }
}
