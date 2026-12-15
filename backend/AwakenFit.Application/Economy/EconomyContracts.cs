using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Economy;

namespace AwakenFit.Application.Economy;

public sealed record ItemDto(string Key, LocalizedText Name, LocalizedText Description, ItemKind Kind, Rarity Rarity, string Icon, string? Slot,
    IReadOnlyDictionary<string, int> Stats, IReadOnlyDictionary<string, double> Bonuses, string? Set, ItemLook? Look, int MinLevel, long Value,
    bool Sellable, ConsumableEffect? Effect, CompanionSpec? Companion, bool Stackable)
{
    public static ItemDto From(string key, ItemSpec s) => new(key, s.Name, s.Description, s.Kind, s.Rarity, s.Icon, s.Slot, s.Stats, s.Bonuses,
        s.Set, s.Look, s.MinLevel, s.Value, s.Sellable && s.Value > 0, s.Effect, s.Companion, s.Stackable);
}

public sealed record EnhanceCostDto(int Target, double Chance, long Gold, int Stones, int StonesOwned);

public sealed record InventoryEntryDto(Guid Id, string ItemKey, int Quantity, int Enhancement, string? EquippedSlot, string? CosmeticSlot,
    bool IsCompanion, int? CompanionLevel, IReadOnlyDictionary<string, int> Stats, IReadOnlyDictionary<string, double> Bonuses,
    EnhanceCostDto? NextEnhance, long SellPrice, DateTimeOffset AcquiredAt);

public sealed record ItemEffectDto(Guid Id, string ItemKey, EffectType Type, double Amount, DateTimeOffset StartsAt, DateTimeOffset EndsAt);

public sealed record GearSetDto(string Key, LocalizedText Name, IReadOnlyList<string> Pieces, IReadOnlyList<SetBonus> Tiers, int Equipped,
    IReadOnlyList<int> ActiveTiers);

public sealed record LoadoutDto(IReadOnlyDictionary<string, Guid> Equipped, IReadOnlyDictionary<string, Guid> Cosmetics, Guid? Companion, bool ShowGear);

public sealed record InventoryDto(long Gold, long Diamonds, int Level, IReadOnlyList<InventoryEntryDto> Items, IReadOnlyDictionary<string, ItemDto> Catalog,
    LoadoutDto Loadout, IReadOnlyList<GearSetDto> Sets, IReadOnlyList<ItemEffectDto> Effects, int MaxEffects, CompanionLook? Companion,
    IReadOnlyDictionary<string, LookOverride> Looks);

public sealed record PriceDto(long Gold, long Diamonds);

public sealed record OfferDto(string Key, ItemDto Item, int Quantity, PriceDto Price, PriceDto BasePrice, bool InRotation, int DailyLimit,
    int BoughtToday, bool Locked, int MinLevel, string Category, bool Owned, string MinRank = "E");

public sealed record MarketDto(DateOnly Day, DateTimeOffset ResetsAt, long Gold, long Diamonds, int Level, double ChaDiscount, double RotationDiscount,
    IReadOnlyList<OfferDto> Rotation, IReadOnlyList<OfferDto> Offers);

public sealed record DropOddsDto(string ItemKey, LocalizedText Name, string Icon, Rarity Rarity, double Percent, int Min, int Max);

public sealed record ChestOddsDto(string ItemKey, int Rolls, long GoldMin, long GoldMax, long DiamondsMin, long DiamondsMax, double LootChance,
    IReadOnlyList<DropOddsDto> Odds);

public sealed record DropDto(string ItemKey, int Quantity, Rarity Rarity);

public sealed record ChestResultDto(string ChestKey, long Gold, long Diamonds, IReadOnlyList<DropDto> Items, Rarity Best, InventoryDto Inventory);

public sealed record EnhanceResultDto(bool Success, int Level, double Chance, long Gold, int Stones, InventoryDto Inventory);

public sealed record StatLineDto(string Key, double Before, double After);

/// <summary>K4 — trying an item on: the stat and derived changes and how the slot would look.</summary>
public sealed record PreviewDto(string ItemKey, string? Slot, IReadOnlyList<StatLineDto> Stats, IReadOnlyList<StatLineDto> Derived, LookOverride? Look);

public sealed record BuyRequest(int Count = 1);
public sealed record EquipRequest(Guid ItemId);
public sealed record UnequipRequest(string Slot, bool Cosmetic);
public sealed record CompanionRequest(Guid? ItemId);
public sealed record ShowGearRequest(bool Show);
public sealed record SellRequest(int Quantity = 1);
public sealed record PreviewRequest(string ItemKey, int Enhancement = 0);

public sealed record AdminGiveItemRequest(string ItemKey, int Quantity, string? Reason);
public sealed record AdminWalletRequest(long Gold, long Diamonds, string? Reason);

public sealed record EconomyDayDto(DateOnly Day, long GoldEarned, long GoldSpent, long DiamondsEarned, long DiamondsSpent);
public sealed record TopItemDto(string Ref, int Count, long Gold, long Diamonds);

/// <summary>P3 — economy dashboard.</summary>
public sealed record EconomyDashboardDto(long GoldInCirculation, long DiamondsInCirculation, int Holders, double AverageGold, double MedianGold,
    IReadOnlyList<EconomyDayDto> Days, IReadOnlyList<TopItemDto> TopItems, double WeeklyGoldInflation, double PriceMultiplier,
    IReadOnlyDictionary<string, long> SpentByReason);

public sealed record CollectionEntryDto(ItemDto Item, bool Owned);
public sealed record CollectionDto(IReadOnlyList<CollectionEntryDto> Items, int OwnedCount);
