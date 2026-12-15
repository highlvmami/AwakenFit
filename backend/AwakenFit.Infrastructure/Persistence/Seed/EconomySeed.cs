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
        ("weapon-sword-mithril", PartSlots.Weapon, "Mithril kılıç", "Mithril sword", "sword", "#67e8f9", "#0e7490"),
        ("weapon-greatsword-dragon", PartSlots.Weapon, "Ejder dişi", "Dragon fang", "greatsword", "#dc2626", "#7f1d1d"),
        ("weapon-axe-titan", PartSlots.Weapon, "Titan baltası", "Titan axe", "axe", "#94a3b8", "#0f172a"),
        ("weapon-dagger-ghost", PartSlots.Weapon, "Hayalet hançer", "Ghost dagger", "dagger", "#e2e8f0", "#6366f1"),
        ("weapon-staff-void", PartSlots.Weapon, "Boşluk asası", "Void staff", "staff", "#312e81", "#a855f7"),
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

    private static ItemSpec Pet(string tr, string en, Rarity r, string icon, string shape, string color, string stat, double perLevel, int max, long value,
        Dictionary<string, double>? bonuses = null) => new()
    {
        Name = T(tr, en), Kind = ItemKind.Companion, Rarity = r, Icon = icon, Value = value, Sellable = false,
        Description = T("Seninle birlikte seviye atlar.", "Levels up with you."),
        Companion = new CompanionSpec { Shape = shape, Color = color, Stat = stat, PerLevel = perLevel, MaxBonus = max, Bonuses = bonuses ?? new() },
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

        // Stage 16: a proper progression of gear. Prices are high on purpose; the top tier takes weeks of training to afford.
        ("gear-steel-sword", Gear("Çelik kılıç", "Steel sword", Rarity.Rare, "⚔️", EquipSlots.Weapon, S(("STR", 2)), B(("physicalDamage", 18), ("critChance", 1)), 700,
            "weapon-sword-iron", level: 8)),
        ("gear-mithril-sword", Gear("Mithril kılıç", "Mithril sword", Rarity.Epic, "⚔️", EquipSlots.Weapon, S(("STR", 5)), B(("physicalDamage", 40), ("critChance", 3)), 9000,
            "weapon-sword-mithril", level: 20)),
        ("gear-titan-axe", Gear("Titan baltası", "Titan axe", Rarity.Epic, "🪓", EquipSlots.Weapon, S(("STR", 6), ("END", 2)), B(("physicalDamage", 48), ("critDamage", 15)), 14000,
            "weapon-axe-titan", level: 25)),
        ("gear-ghost-dagger", Gear("Hayalet hançer", "Ghost dagger", Rarity.Legendary, "🗡️", EquipSlots.Weapon, S(("AGI", 7), ("PRE", 4)), B(("physicalDamage", 40), ("critChance", 10), ("attackSpeed", 0.08)), 30000,
            "weapon-dagger-ghost", level: 30)),
        ("gear-void-staff", Gear("Boşluk asası", "Void staff", Rarity.Legendary, "🪄", EquipSlots.Weapon, S(("INT", 8), ("WIL", 5)), B(("skillDamage", 60), ("maxMp", 80)), 32000,
            "weapon-staff-void", level: 30)),
        ("gear-dragon-fang", Gear("Ejder dişi", "Dragon fang", Rarity.Legendary, "🐉", EquipSlots.Weapon, S(("STR", 8), ("AGI", 3)), B(("physicalDamage", 75), ("critDamage", 20)), 45000,
            "weapon-greatsword-dragon", level: 35)),
        ("gear-celestial-blade", Gear("Semavi kılıç", "Celestial blade", Rarity.Mythic, "✨", EquipSlots.Weapon, S(("STR", 12), ("AGI", 6), ("LUK", 5)),
            B(("physicalDamage", 130), ("critChance", 8), ("critDamage", 40)), 180000, "weapon-greatsword-sun", level: 50)),

        ("mithril-helm", Gear("Mithril miğfer", "Mithril helm", Rarity.Epic, "⛑️", EquipSlots.Head, S(("END", 5)), B(("defense", 12), ("maxHp", 80)), 5500,
            "head-helmet", "#67e8f9", "set-mithril", 20)),
        ("mithril-plate", Gear("Mithril zırh", "Mithril plate", Rarity.Epic, "🛡️", EquipSlots.Torso, S(("END", 7), ("STR", 3)), B(("defense", 20), ("maxHp", 120)), 8000,
            "torso-armor", "#67e8f9", "set-mithril", 20)),
        ("mithril-gauntlets", Gear("Mithril eldiven", "Mithril gauntlets", Rarity.Epic, "🧤", EquipSlots.Hands, S(("STR", 5)), B(("defense", 8), ("physicalDamage", 10)), 5500,
            "hands-gauntlets", "#67e8f9", "set-mithril", 20)),
        ("mithril-greaves", Gear("Mithril dizlik", "Mithril greaves", Rarity.Epic, "🦿", EquipSlots.Legs, S(("END", 5)), B(("defense", 12), ("maxHp", 60)), 5500,
            "legs-greaves", "#67e8f9", "set-mithril", 20)),
        ("dragon-helm", Gear("Ejder miğferi", "Dragon helm", Rarity.Mythic, "🐲", EquipSlots.Head, S(("END", 8), ("STR", 4)), B(("defense", 22), ("maxHp", 150)), 40000,
            "head-helmet", "#dc2626", "set-dragon", 40)),
        ("dragon-plate", Gear("Ejder zırhı", "Dragon plate", Rarity.Mythic, "🐲", EquipSlots.Torso, S(("END", 12), ("STR", 6)), B(("defense", 38), ("maxHp", 260)), 70000,
            "torso-armor", "#dc2626", "set-dragon", 40)),
        ("dragon-gauntlets", Gear("Ejder eldiveni", "Dragon gauntlets", Rarity.Mythic, "🧤", EquipSlots.Hands, S(("STR", 9)), B(("physicalDamage", 22), ("critDamage", 20)), 40000,
            "hands-gauntlets", "#dc2626", "set-dragon", 40)),
        ("dragon-greaves", Gear("Ejder dizliği", "Dragon greaves", Rarity.Mythic, "🐲", EquipSlots.Legs, S(("END", 8), ("AGI", 3)), B(("defense", 24), ("maxHp", 150)), 40000,
            "legs-greaves", "#dc2626", "set-dragon", 40)),
        ("gear-sprint-boots", Gear("Sprint çizmeleri", "Sprint boots", Rarity.Epic, "👟", EquipSlots.Feet, S(("AGI", 5)), B(("dodgeRate", 3), ("attackSpeed", 0.04)), 6000,
            "feet-boots", "#f97316", level: 15)),
        ("ring-mithril", Gear("Mithril yüzük", "Mithril ring", Rarity.Epic, "💍", EquipSlots.Ring, S(("STR", 4), ("END", 2)), B(("physicalDamage", 8), ("maxHp", 40)), 2400, level: 18)),
        ("ring-dragon", Gear("Ejder yüzüğü", "Dragon ring", Rarity.Legendary, "💍", EquipSlots.Ring, S(("STR", 6), ("PRE", 3)), B(("physicalDamage", 14), ("critChance", 5)), 18000, level: 30)),
        ("necklace-vampire", Gear("Vampir kolyesi", "Vampire pendant", Rarity.Legendary, "📿", EquipSlots.Necklace, S(("END", 5), ("WIL", 3)), B(("maxHp", 100), ("hpRegen", 2)), 22000,
            "necklace-pendant", "#be123c", level: 28)),
        ("ring-celestial", Gear("Semavi yüzük", "Celestial ring", Rarity.Mythic, "💍", EquipSlots.Ring, S(("STR", 6), ("AGI", 6), ("INT", 6), ("LUK", 4)),
            B(("physicalDamage", 20), ("critChance", 6), ("maxHp", 120)), 120000, level: 45)),
        ("potion-hp-huge", Potion("Dev can iksiri", "Huge health potion", "Savaşta 500 HP yeniler.", "Restores 500 HP in battle.",
            Rarity.Epic, "❤️", EffectType.HpPotion, 500, 0, 260, level: 25)),
        ("potion-mp-huge", Potion("Dev mana iksiri", "Huge mana potion", "Savaşta 250 MP yeniler.", "Restores 250 MP in battle.",
            Rarity.Epic, "💙", EffectType.MpPotion, 250, 0, 260, level: 25)),

        // companions with two bonuses each, from common to mythic
        ("pet-pup", Pet("Yavru köpek", "Pup", Rarity.Common, "🐕", "wolf", "#a16207", "END", 0.15, 4, 600, B(("maxHp", 30)))),
        ("pet-bear", Pet("Ayı", "Bear", Rarity.Rare, "🐻", "bear", "#78350f", "END", 0.2, 10, 4000, B(("maxHp", 120), ("defense", 6)))),
        ("pet-fox", Pet("Kızıl tilki", "Red fox", Rarity.Rare, "🦊", "fox", "#ea580c", "AGI", 0.2, 10, 4000, B(("dodgeRate", 4), ("lootChance", 4)))),
        ("pet-battle-wolf", Pet("Savaş kurdu", "Battle wolf", Rarity.Epic, "🐺", "wolf", "#475569", "STR", 0.2, 12, 25000, B(("attackSpeed", 0.12), ("physicalDamage", 14)))),
        ("pet-thunder-bear", Pet("Fırtına ayısı", "Thunder bear", Rarity.Legendary, "🐻", "bear", "#3b82f6", "END", 0.25, 14, 90000, B(("maxHp", 300), ("defense", 16), ("damageReduction", 4)))),
        ("pet-phoenix", Pet("Anka kuşu", "Phoenix", Rarity.Mythic, "🔥", "drake", "#f97316", "WIL", 0.25, 16, 250000, B(("hpRegen", 6), ("skillDamage", 30), ("maxMp", 80)))),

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
        // rank chests: one-time gift on promotion, and a market item for the rank and above
        ("chest-rank-d", Chest("D rütbe sandığı", "Rank D chest", Rarity.Rare, "🧰", 300, new DropTable
        {
            Rolls = 2, GoldMin = 100, GoldMax = 250, DiamondsMin = 1, DiamondsMax = 3,
            Entries = [D("mat-stone", 30, 2, 4), D("potion-xp-small", 15), D("gear-hunter-dagger", 8), D("gear-wind-shoes", 8), D("necklace-sage", 8), D("ring-luck", 8), D("pet-slime", 4)],
        })),
        ("chest-rank-c", Chest("C rütbe sandığı", "Rank C chest", Rarity.Epic, "🎁", 700, new DropTable
        {
            Rolls = 3, GoldMin = 250, GoldMax = 600, DiamondsMin = 2, DiamondsMax = 5,
            Entries = [D("mat-stone", 25, 3, 5), D("potion-xp", 12), D("gear-war-axe", 8), D("gear-sage-staff", 8), D("knight-helm", 6), D("knight-plate", 6),
                D("ring-power", 6), D("pet-owl", 4), D("pet-cat", 4), D("cos-crimson-coat", 4)],
        })),
        ("chest-rank-b", Chest("B rütbe sandığı", "Rank B chest", Rarity.Epic, "🎁", 1500, new DropTable
        {
            Rolls = 3, GoldMin = 600, GoldMax = 1400, DiamondsMin = 4, DiamondsMax = 9,
            Entries = [D("mat-stone", 20, 4, 6), D("potion-xp", 12), D("berserk-helm", 6), D("berserk-plate", 6), D("berserk-gauntlets", 6), D("berserk-greaves", 6),
                D("gear-blood-axe", 5), D("gear-venom-dagger", 5), D("gear-frost-staff", 5), D("ring-focus", 5), D("pet-ember-cat", 3), D("pet-frost-owl", 3)],
        })),
        ("chest-rank-a", Chest("A rütbe sandığı", "Rank A chest", Rarity.Legendary, "🎁", 3500, new DropTable
        {
            Rolls = 4, GoldMin = 1500, GoldMax = 3500, DiamondsMin = 8, DiamondsMax = 18,
            Entries = [D("mat-stone", 18, 5, 8), D("potion-hp-large", 10), D("potion-mp-large", 10), D("gear-shadow-blade", 6), D("shadow-hood", 6),
                D("gear-monarch-sword", 4), D("gear-mithril-sword", 5), D("gear-titan-axe", 5), D("ring-mithril", 5), D("pet-battle-wolf", 3)],
        })),
        ("chest-rank-s", Chest("S rütbe sandığı", "Rank S chest", Rarity.Legendary, "👑", 9000, new DropTable
        {
            Rolls = 5, GoldMin = 4000, GoldMax = 9000, DiamondsMin = 20, DiamondsMax = 45,
            Entries = [D("mat-stone", 15, 6, 10), D("potion-hp-huge", 10), D("potion-mp-huge", 10), D("gear-monarch-sword", 8), D("gear-titan-axe", 6),
                D("ring-dragon", 4), D("necklace-vampire", 4), D("ring-celestial", 2), D("pet-thunder-bear", 2), D("pet-phoenix", 1)],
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
        ("set-mithril", new SetSpec
        {
            Name = T("Mithril seti", "Mithril set"), Pieces = ["mithril-helm", "mithril-plate", "mithril-gauntlets", "mithril-greaves"],
            Tiers = [new() { Pieces = 2, Bonuses = B(("defense", 14), ("maxHp", 60)) }, new() { Pieces = 4, Stats = S(("END", 8), ("STR", 4)), Bonuses = B(("damageReduction", 5), ("physicalDamage", 12)) }],
        }),
        ("set-dragon", new SetSpec
        {
            Name = T("Ejder seti", "Dragon set"), Pieces = ["dragon-helm", "dragon-plate", "dragon-gauntlets", "dragon-greaves"],
            Tiers = [new() { Pieces = 2, Bonuses = B(("maxHp", 200), ("physicalDamage", 20)) }, new() { Pieces = 4, Stats = S(("STR", 12), ("END", 12)), Bonuses = B(("damageReduction", 10), ("critDamage", 30), ("defense", 40)) }],
        }),
        ("set-shadow", new SetSpec
        {
            Name = T("Gölge seti", "Shadow set"), Pieces = ["shadow-hood", "shadow-cloak", "shadow-gloves", "shadow-boots"],
            Tiers = [new() { Pieces = 2, Stats = S(("AGI", 4)), Bonuses = B(("dodgeRate", 2)) }, new() { Pieces = 4, Stats = S(("STR", 5)), Bonuses = B(("critChance", 5)) }],
        }),
    ];

    private static OfferSpec O(string item, string category, long gold, long diamonds = 0, OfferKind kind = OfferKind.Permanent, int weight = 10,
        int level = 1, int quantity = 1, int limit = 0, string rank = "E") => new()
    {
        Item = item, Category = category, PriceGold = gold, PriceDiamonds = diamonds, Kind = kind, Weight = weight, MinLevel = level,
        Quantity = quantity, DailyLimit = limit, MinRank = rank,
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
        // Stage 16: the long road. Gold prices are meant to take a long time to save up.
        ("offer-steel-sword", O("gear-steel-sword", "gear", 2400, level: 8)),
        ("offer-mithril-sword", O("gear-mithril-sword", "gear", 32000, level: 20)),
        ("offer-titan-axe", O("gear-titan-axe", "gear", 48000, level: 25)),
        ("offer-ghost-dagger", O("gear-ghost-dagger", "gear", 110000, level: 30)),
        ("offer-void-staff", O("gear-void-staff", "gear", 115000, level: 30)),
        ("offer-dragon-fang", O("gear-dragon-fang", "gear", 0, 450, level: 35)),
        ("offer-celestial-blade", O("gear-celestial-blade", "gear", 0, 1500, level: 50)),
        ("offer-mithril-helm", O("mithril-helm", "gear", 19000, level: 20)),
        ("offer-mithril-plate", O("mithril-plate", "gear", 28000, level: 20)),
        ("offer-mithril-gauntlets", O("mithril-gauntlets", "gear", 19000, level: 20)),
        ("offer-mithril-greaves", O("mithril-greaves", "gear", 19000, level: 20)),
        ("offer-dragon-helm", O("dragon-helm", "gear", 0, 350, level: 40)),
        ("offer-dragon-plate", O("dragon-plate", "gear", 0, 600, level: 40)),
        ("offer-dragon-gauntlets", O("dragon-gauntlets", "gear", 0, 350, level: 40)),
        ("offer-dragon-greaves", O("dragon-greaves", "gear", 0, 350, level: 40)),
        ("offer-sprint-boots", O("gear-sprint-boots", "gear", 21000, level: 15)),
        ("offer-ring-mithril", O("ring-mithril", "gear", 8500, level: 18)),
        ("offer-ring-dragon", O("ring-dragon", "gear", 0, 220, level: 30)),
        ("offer-necklace-vampire", O("necklace-vampire", "gear", 0, 260, level: 28)),
        ("offer-ring-celestial", O("ring-celestial", "gear", 0, 1100, level: 45)),
        ("offer-potion-hp-huge", O("potion-hp-huge", "potion", 600, level: 25)),
        ("offer-potion-mp-huge", O("potion-mp-huge", "potion", 600, level: 25)),
        ("offer-pet-pup", O("pet-pup", "companion", 2000)),
        ("offer-pet-bear", O("pet-bear", "companion", 14000, level: 8)),
        ("offer-pet-fox", O("pet-fox", "companion", 14000, level: 8)),
        ("offer-pet-battle-wolf", O("pet-battle-wolf", "companion", 85000, level: 20)),
        ("offer-pet-thunder-bear", O("pet-thunder-bear", "companion", 0, 400, level: 30)),
        ("offer-pet-phoenix", O("pet-phoenix", "companion", 0, 1200, level: 45)),
        ("offer-rank-d-chest", O("chest-rank-d", "chest", 4000, rank: "D")),
        ("offer-rank-c-chest", O("chest-rank-c", "chest", 9000, rank: "C")),
        ("offer-rank-b-chest", O("chest-rank-b", "chest", 0, 120, rank: "B")),
        ("offer-rank-a-chest", O("chest-rank-a", "chest", 0, 300, rank: "A")),
        ("offer-rank-s-chest", O("chest-rank-s", "chest", 0, 700, rank: "S")),
        ("offer-rank-b-potion", O("potion-hp-huge", "potion", 450, rank: "B", level: 25)),
        ("offer-rank-a-phoenix", O("pet-phoenix", "companion", 0, 1000, rank: "A", level: 45)),
        ("rot-mithril-sword", O("gear-mithril-sword", "gear", 26000, kind: OfferKind.Rotation, weight: 6, level: 20)),
        ("rot-titan-axe", O("gear-titan-axe", "gear", 39000, kind: OfferKind.Rotation, weight: 5, level: 25)),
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
        await RaisePricesAsync(db, now, ct);
    }

    /// <summary>Stage 16: gold prices of the early gear, companion and chest offers go up once, unless an admin has set them.</summary>
    private static async Task RaisePricesAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var raise = Offers.Where(o => o.Spec.PriceGold > 0 && o.Spec.Kind == OfferKind.Permanent && o.Key.StartsWith("offer-") && o.Spec.MinLevel < 20
                && o.Spec.Category is "gear" or "companion" or "chest" && !Stage16.Contains(o.Key))
            .ToDictionary(o => o.Key, o => (Old: o.Spec.PriceGold, Factor: o.Spec.Category == "chest" ? 2 : 3));
        var rows = await db.ContentDefinitions.Where(c => c.Type == ContentTypes.Offer && c.UpdatedAt == c.CreatedAt).ToListAsync(ct);
        foreach (var row in rows)
        {
            if (!raise.TryGetValue(row.Key, out var r)) continue;
            var node = JsonNode.Parse(row.Json)!.AsObject();
            if ((long?)node["priceGold"] != r.Old) continue;
            node["priceGold"] = r.Old * r.Factor;
            row.Update(ContentService.Validate(row.Type, node), row.IsActive, row.SortOrder, row.CreatedAt.AddSeconds(1));
        }
        await db.SaveChangesAsync(ct);
    }

    private static readonly HashSet<string> Stage16 = Offers.Select(o => o.Key).SkipWhile(k => k != "rot-sun-blade").ToHashSet();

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
