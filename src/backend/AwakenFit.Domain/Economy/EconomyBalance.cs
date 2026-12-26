namespace AwakenFit.Domain.Economy;

/// <summary>Stage 7 economy numbers, edited in Admin → Economy (setting "economy").</summary>
public sealed record EconomyBalance
{
    public const string SettingKey = "economy";

    /// <summary>P3 — every market price is multiplied by this (inflation control).</summary>
    public double PriceMultiplier { get; init; } = 1;
    /// <summary>Share of an item's value paid back when it is sold.</summary>
    public double SellRatio { get; init; } = 0.3;
    /// <summary>E2 — how many rotation offers the market shows each day, and their discount.</summary>
    public int RotationSize { get; init; } = 4;
    public double RotationDiscount { get; init; } = 0.25;
    /// <summary>J4 — timed effects (XP potion, streak shield) active at once.</summary>
    public int MaxActiveEffects { get; init; } = 3;

    /// <summary>C3 — success chance in % for reaching +1 … +10 (index 0 = +1). Shown to the user.</summary>
    public List<double> EnhanceRates { get; init; } = [100, 100, 95, 90, 80, 70, 60, 50, 40, 30];
    /// <summary>C3 — enhancement stones needed for +1 … +10.</summary>
    public List<int> EnhanceStones { get; init; } = [1, 1, 1, 2, 2, 3, 3, 4, 5, 6];
    /// <summary>C3 — gold for one attempt = base × rarity factor × target level.</summary>
    public long EnhanceGoldBase { get; init; } = 50;
    public List<double> RarityFactors { get; init; } = [1, 1.5, 2.5, 4, 6];
    /// <summary>C3 — each + level raises the item's own stats and bonuses by this share (0.1 = +10 % per level).</summary>
    public double EnhanceStatPerLevel { get; init; } = 0.1;
    /// <summary>Item key of the enhancement stone.</summary>
    public string StoneItem { get; init; } = "mat-stone";

    /// <summary>C2 — how strongly the loot-chance value (LUK) favours rarer drops.</summary>
    public double LuckRarityFactor { get; init; } = 1;

    public int MaxEnhance => EnhanceRates.Count;

    public void Validate()
    {
        void Range(string name, double v, double min, double max)
        {
            if (double.IsNaN(v) || v < min || v > max) throw new DomainException($"{name} must be between {min} and {max}", "ECONOMY_INVALID");
        }
        Range(nameof(PriceMultiplier), PriceMultiplier, 0.1, 10);
        Range(nameof(SellRatio), SellRatio, 0, 1);
        Range(nameof(RotationSize), RotationSize, 0, 12);
        Range(nameof(RotationDiscount), RotationDiscount, 0, 0.9);
        Range(nameof(MaxActiveEffects), MaxActiveEffects, 1, 10);
        Range(nameof(EnhanceGoldBase), EnhanceGoldBase, 0, 1_000_000);
        Range(nameof(EnhanceStatPerLevel), EnhanceStatPerLevel, 0, 1);
        Range(nameof(LuckRarityFactor), LuckRarityFactor, 0, 10);
        if (EnhanceRates.Count is < 1 or > 20 || EnhanceRates.Any(r => r is <= 0 or > 100))
            throw new DomainException("Enhancement rates must be 1-20 values in (0, 100]", "ECONOMY_INVALID");
        if (EnhanceStones.Count != EnhanceRates.Count || EnhanceStones.Any(s => s is < 0 or > 99))
            throw new DomainException("One stone cost (0-99) per enhancement level", "ECONOMY_INVALID");
        if (RarityFactors.Count != 5 || RarityFactors.Any(f => f is <= 0 or > 100))
            throw new DomainException("Five rarity factors are needed", "ECONOMY_INVALID");
        if (string.IsNullOrWhiteSpace(StoneItem)) throw new DomainException("Stone item is required", "ECONOMY_INVALID");
    }
}
