using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Progression;

namespace AwakenFit.Domain.Economy;

/// <summary>C1 — Common, Rare, Epic, Legendary, Mythic.</summary>
public enum Rarity { Common, Rare, Epic, Legendary, Mythic }

public enum ItemKind
{
    /// <summary>C1 — gives stats, shows on the character unless a cosmetic covers the slot.</summary>
    Equipment,
    /// <summary>C4 — changes only the look of a slot.</summary>
    Cosmetic,
    /// <summary>J4 — potions, shields, fatigue relief.</summary>
    Consumable,
    /// <summary>C3 — enhancement stones and other crafting goods.</summary>
    Material,
    /// <summary>C2 — opens into items, gold and diamonds.</summary>
    Chest,
    /// <summary>C5 — a pet that levels with the user.</summary>
    Companion,
}

/// <summary>C1 equipment slots: weapon, armour (head, torso, hands, legs, feet) and accessories (ring, necklace).</summary>
public static class EquipSlots
{
    public const string Weapon = "weapon";
    public const string Head = "head";
    public const string Torso = "torso";
    public const string Hands = "hands";
    public const string Legs = "legs";
    public const string Feet = "feet";
    public const string Ring = "ring";
    public const string Necklace = "necklace";

    public static readonly IReadOnlyList<string> All = [Weapon, Head, Torso, Hands, Legs, Feet, Ring, Necklace];
    /// <summary>Slots a cosmetic can cover (C4). Rings are too small to see.</summary>
    public static readonly IReadOnlyList<string> Visible = [Weapon, Head, Torso, Hands, Legs, Feet, Necklace];

    public static bool IsKnown(string? slot) => slot is not null && All.Contains(slot);
}

/// <summary>Derived-value keys that gear may raise directly (spec §4.2 "+ ekipman", "+ silah hasarı", "+ zırh").</summary>
public static class GearBonusKeys
{
    public static readonly IReadOnlyList<string> All =
    [
        "maxHp", "maxMp", "physicalDamage", "skillDamage", "defense", "hitRate", "dodgeRate", "critChance", "critDamage",
        "attackSpeed", "damageReduction", "hpRegen", "mpRegen", "debuffResist", "lootChance", "marketDiscount",
    ];
}

public enum EffectType { XpBoost, StreakShield, FatigueRelief, HpPotion, MpPotion }

/// <summary>J4 — what a consumable does when used.</summary>
public sealed record ConsumableEffect
{
    public EffectType Type { get; init; }
    /// <summary>XpBoost: 1.5 = +50 % XP. FatigueRelief: share of fatigue removed (0.5). Potions: HP/MP restored.</summary>
    public double Amount { get; init; }
    /// <summary>XpBoost duration; StreakShield: how long the shield waits for a missed day.</summary>
    public double Hours { get; init; }

    public void Validate()
    {
        var ok = Type switch
        {
            EffectType.XpBoost => Amount is > 1 and <= 3 && Hours is > 0 and <= 72,
            EffectType.StreakShield => Hours is >= 24 and <= 24 * 14,
            EffectType.FatigueRelief => Amount is > 0 and <= 1,
            EffectType.HpPotion or EffectType.MpPotion => Amount is > 0 and <= 100_000,
            _ => false,
        };
        if (!ok) throw new DomainException($"Effect '{Type}' values are out of range", "CONTENT_INVALID");
    }

    /// <summary>Effects that run for a while and count against the active-effect limit.</summary>
    public bool IsTimed => Type is EffectType.XpBoost or EffectType.StreakShield;
}

/// <summary>One line of a chest's drop table (C2).</summary>
public sealed record DropEntry
{
    public string Item { get; init; } = string.Empty;
    public int Weight { get; init; } = 1;
    public int Min { get; init; } = 1;
    public int Max { get; init; } = 1;
}

/// <summary>C2 — what a chest can give. The odds are shown to the user.</summary>
public sealed record DropTable
{
    /// <summary>How many item rolls one chest makes.</summary>
    public int Rolls { get; init; } = 1;
    public long GoldMin { get; init; }
    public long GoldMax { get; init; }
    public long DiamondsMin { get; init; }
    public long DiamondsMax { get; init; }
    public List<DropEntry> Entries { get; init; } = new();

    public void Validate()
    {
        if (Rolls is < 0 or > 10) throw new DomainException("Rolls must be 0-10", "CONTENT_INVALID");
        if (GoldMin < 0 || GoldMax < GoldMin || GoldMax > 1_000_000 || DiamondsMin < 0 || DiamondsMax < DiamondsMin || DiamondsMax > 10_000)
            throw new DomainException("Gold and diamond ranges are invalid", "CONTENT_INVALID");
        if (Rolls > 0 && Entries.Count == 0) throw new DomainException("A chest with rolls needs drop entries", "CONTENT_INVALID");
        if (Entries.Count > 40) throw new DomainException("At most 40 drop entries", "CONTENT_INVALID");
        foreach (var e in Entries)
            if (string.IsNullOrWhiteSpace(e.Item) || e.Weight is < 1 or > 100_000 || e.Min < 1 || e.Max < e.Min || e.Max > 99)
                throw new DomainException($"Drop entry '{e.Item}' is invalid", "CONTENT_INVALID");
    }
}

/// <summary>C5 — the pet's look and its small passive bonus.</summary>
public sealed record CompanionSpec
{
    /// <summary>Client renderer: wolf, owl, slime, drake, cat.</summary>
    public string Shape { get; init; } = "wolf";
    public string Color { get; init; } = "#94a3b8";
    /// <summary>Stat the companion raises.</summary>
    public string Stat { get; init; } = "STR";
    /// <summary>Stat points per companion level (rounded down), capped by <see cref="MaxBonus"/>.</summary>
    public double PerLevel { get; init; } = 0.2;
    public int MaxBonus { get; init; } = 10;
    /// <summary>Extra derived bonuses (max HP, attack speed...) that grow together with the stat and reach these values at the cap.</summary>
    public Dictionary<string, double> Bonuses { get; init; } = new();

    public void Validate()
    {
        StatMap.Code(Stat);
        if (Bonuses.Count > 6 || Bonuses.Any(kv => !GearBonusKeys.All.Contains(kv.Key) || double.IsNaN(kv.Value) || kv.Value is < 0 or > 1000))
            throw new DomainException("Companion bonuses: known keys, 0-1000", "CONTENT_INVALID");
        if (string.IsNullOrWhiteSpace(Shape) || Shape.Length > 30 || !Character.CharacterAppearance.IsColor(Color))
            throw new DomainException("Companion shape and colour are required", "CONTENT_INVALID");
        if (PerLevel is < 0 or > 5 || MaxBonus is < 0 or > 100) throw new DomainException("Companion bonus is out of range", "CONTENT_INVALID");
    }
}

/// <summary>How an item shows on the 3D character: a character part (Stage 6) in a character slot, optionally recoloured.</summary>
public sealed record ItemLook
{
    public string Part { get; init; } = string.Empty;
    public string? Color { get; init; }
}

/// <summary>
/// An item, stored as "item" content so admins can add gear, potions, chests and pets without code (spec §10).
/// </summary>
public sealed record ItemSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public ItemKind Kind { get; init; }
    public Rarity Rarity { get; init; }
    public string Icon { get; init; } = "📦";
    /// <summary>Equipment and cosmetics: which slot.</summary>
    public string? Slot { get; init; }
    /// <summary>Equipment: flat stat points (STR, END ...).</summary>
    public Dictionary<string, int> Stats { get; init; } = new();
    /// <summary>Equipment: direct derived bonuses (physicalDamage for weapons, defense for armour ...).</summary>
    public Dictionary<string, double> Bonuses { get; init; } = new();
    /// <summary>K3 — set content key.</summary>
    public string? Set { get; init; }
    public ItemLook? Look { get; init; }
    /// <summary>J8 — level needed to equip or use.</summary>
    public int MinLevel { get; init; } = 1;
    /// <summary>Gold value; selling pays a share of it.</summary>
    public long Value { get; init; }
    public bool Sellable { get; init; } = true;
    public ConsumableEffect? Effect { get; init; }
    public DropTable? Drops { get; init; }
    public CompanionSpec? Companion { get; init; }

    public bool Stackable => Kind is ItemKind.Consumable or ItemKind.Material or ItemKind.Chest;
    public bool Enhanceable => Kind == ItemKind.Equipment;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr) || Name.Tr.Length > 60) throw new DomainException("Name is required (max 60)", "CONTENT_INVALID");
        if ((Description.Tr?.Length ?? 0) > 400) throw new DomainException("Description is too long", "CONTENT_INVALID");
        if (string.IsNullOrWhiteSpace(Icon) || Icon.Length > 8) throw new DomainException("Icon must be a short emoji", "CONTENT_INVALID");
        if (MinLevel is < 1 or > 1000 || Value is < 0 or > 10_000_000) throw new DomainException("Level or value out of range", "CONTENT_INVALID");
        if (Kind is ItemKind.Equipment or ItemKind.Cosmetic)
        {
            if (!EquipSlots.IsKnown(Slot)) throw new DomainException($"Unknown slot '{Slot}'", "CONTENT_INVALID");
            if (Kind == ItemKind.Cosmetic && (Slot == EquipSlots.Ring || Look is null))
                throw new DomainException("A cosmetic needs a visible slot and a look", "CONTENT_INVALID");
        }
        else if (Slot is not null || Set is not null) throw new DomainException("Only equipment has a slot or set", "CONTENT_INVALID");
        if (Kind != ItemKind.Equipment && (Stats.Count > 0 || Bonuses.Count > 0))
            throw new DomainException("Only equipment gives stats", "CONTENT_INVALID");
        foreach (var (k, v) in Stats)
        {
            StatMap.Code(k);
            if (v is < -100 or > 1000) throw new DomainException("Stat bonus out of range", "CONTENT_INVALID");
        }
        foreach (var (k, v) in Bonuses)
            if (!GearBonusKeys.All.Contains(k) || double.IsNaN(v) || Math.Abs(v) > 100_000)
                throw new DomainException($"Unknown or invalid bonus '{k}'", "CONTENT_INVALID");
        if (Look is not null && string.IsNullOrWhiteSpace(Look.Part)) throw new DomainException("Look needs a part key", "CONTENT_INVALID");
        if (Look?.Color is { } c && !Character.CharacterAppearance.IsColor(c)) throw new DomainException("Look colour is invalid", "CONTENT_INVALID");

        if ((Kind == ItemKind.Consumable) != (Effect is not null)) throw new DomainException("Consumables (and only they) need an effect", "CONTENT_INVALID");
        if ((Kind == ItemKind.Chest) != (Drops is not null)) throw new DomainException("Chests (and only they) need a drop table", "CONTENT_INVALID");
        if ((Kind == ItemKind.Companion) != (Companion is not null)) throw new DomainException("Companions (and only they) need companion data", "CONTENT_INVALID");
        Effect?.Validate();
        Drops?.Validate();
        Companion?.Validate();
    }
}

/// <summary>K3 — a bonus that switches on when enough pieces of the set are equipped.</summary>
public sealed record SetBonus
{
    public int Pieces { get; init; } = 2;
    public Dictionary<string, int> Stats { get; init; } = new();
    public Dictionary<string, double> Bonuses { get; init; } = new();
}

/// <summary>K3 — gear set, "set" content. Pieces point at item keys.</summary>
public sealed record SetSpec
{
    public LocalizedText Name { get; init; } = new("");
    public List<string> Pieces { get; init; } = new();
    public List<SetBonus> Tiers { get; init; } = new();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr) || Name.Tr.Length > 60) throw new DomainException("Name is required (max 60)", "CONTENT_INVALID");
        if (Pieces.Count is < 2 or > 8 || Pieces.Distinct().Count() != Pieces.Count) throw new DomainException("A set has 2-8 distinct pieces", "CONTENT_INVALID");
        if (Tiers.Count is < 1 or > 4) throw new DomainException("A set has 1-4 bonus tiers", "CONTENT_INVALID");
        foreach (var t in Tiers)
        {
            if (t.Pieces < 2 || t.Pieces > Pieces.Count) throw new DomainException("Tier piece count is invalid", "CONTENT_INVALID");
            foreach (var k in t.Stats.Keys) StatMap.Code(k);
            if (t.Bonuses.Keys.Any(k => !GearBonusKeys.All.Contains(k))) throw new DomainException("Unknown set bonus", "CONTENT_INVALID");
        }
        if (Tiers.Select(t => t.Pieces).Distinct().Count() != Tiers.Count) throw new DomainException("Tiers need different piece counts", "CONTENT_INVALID");
    }
}

public enum OfferKind { Permanent, Rotation }

/// <summary>E2 — a market listing, "offer" content. Rotation offers appear on some days only, discounted.</summary>
public sealed record OfferSpec
{
    public string Item { get; init; } = string.Empty;
    public int Quantity { get; init; } = 1;
    public long PriceGold { get; init; }
    public long PriceDiamonds { get; init; }
    public OfferKind Kind { get; init; }
    /// <summary>Rotation: chance weight for the daily pick.</summary>
    public int Weight { get; init; } = 10;
    /// <summary>Per user per local day; 0 = unlimited. Rotation offers default to one.</summary>
    public int DailyLimit { get; init; }
    /// <summary>J8 — shown locked until this level.</summary>
    public int MinLevel { get; init; } = 1;
    /// <summary>Rank-exclusive: shown locked until the hunter reaches this rank (E = open to everyone).</summary>
    public string MinRank { get; init; } = "E";
    /// <summary>Market tab: gear, cosmetic, potion, material, chest, companion.</summary>
    public string Category { get; init; } = "gear";

    public static readonly IReadOnlyList<string> Categories = ["gear", "cosmetic", "potion", "material", "chest", "companion"];

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Item)) throw new DomainException("Offer needs an item", "CONTENT_INVALID");
        if (Quantity is < 1 or > 99) throw new DomainException("Quantity must be 1-99", "CONTENT_INVALID");
        if (PriceGold < 0 || PriceDiamonds < 0 || PriceGold + PriceDiamonds == 0 || PriceGold > 10_000_000 || PriceDiamonds > 100_000)
            throw new DomainException("An offer needs a gold or diamond price", "CONTENT_INVALID");
        if (Weight is < 0 or > 1000 || DailyLimit is < 0 or > 99 || MinLevel is < 1 or > 1000)
            throw new DomainException("Weight, limit or level out of range", "CONTENT_INVALID");
        if (!AwakenFit.Domain.Combat.HunterRanks.IsKnown(MinRank)) throw new DomainException($"Unknown rank '{MinRank}'", "CONTENT_INVALID");
        if (!Categories.Contains(Category)) throw new DomainException($"Unknown category '{Category}'", "CONTENT_INVALID");
    }
}
