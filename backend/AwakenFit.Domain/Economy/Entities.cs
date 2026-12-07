namespace AwakenFit.Domain.Economy;

/// <summary>An owned item. Stackable kinds keep one row with a quantity; gear and pets get a row each (own + level).</summary>
public class InventoryItem
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string ItemKey { get; private set; } = string.Empty;
    public int Quantity { get; private set; } = 1;
    /// <summary>C3 — +0 … +10.</summary>
    public int Enhancement { get; private set; }
    /// <summary>C5 — user's total XP when the pet arrived; the pet levels with the XP earned since.</summary>
    public long CompanionXpStart { get; private set; }
    /// <summary>shop, chest, reward, admin.</summary>
    public string Source { get; private set; } = string.Empty;
    public DateTimeOffset AcquiredAt { get; private set; }

    private InventoryItem() { }

    public static InventoryItem Create(Guid userId, string itemKey, int quantity, string source, DateTimeOffset now, long companionXpStart = 0)
    {
        if (quantity < 1) throw new DomainException("Quantity must be positive", "ITEM_INVALID");
        return new() { UserId = userId, ItemKey = itemKey, Quantity = quantity, Source = source, AcquiredAt = now, CompanionXpStart = companionXpStart };
    }

    public void Add(int quantity) => Quantity += quantity;

    /// <summary>Returns true when the stack is empty and the row should go.</summary>
    public bool Take(int quantity)
    {
        if (quantity < 1 || quantity > Quantity) throw new DomainException("Not enough items", "ITEM_NOT_ENOUGH");
        Quantity -= quantity;
        return Quantity == 0;
    }

    public void SetEnhancement(int level, int max) => Enhancement = Math.Clamp(level, 0, max);
}

/// <summary>What the user wears: equipment per slot (C1), cosmetics per slot (C4) and the active pet (C5).</summary>
public class UserLoadout
{
    public Guid UserId { get; private set; }
    /// <summary>Slot → inventory item id.</summary>
    public Dictionary<string, Guid> Equipped { get; private set; } = new();
    public Dictionary<string, Guid> Cosmetics { get; private set; } = new();
    public Guid? Companion { get; private set; }
    /// <summary>C4 — when false only cosmetics change the look; the gear still gives stats.</summary>
    public bool ShowGear { get; private set; } = true;
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserLoadout() { }

    public static UserLoadout Create(Guid userId, DateTimeOffset now) => new() { UserId = userId, UpdatedAt = now };

    public void Equip(string slot, Guid itemId, bool cosmetic, DateTimeOffset now)
    {
        (cosmetic ? Cosmetics : Equipped)[slot] = itemId;
        UpdatedAt = now;
    }

    public void Unequip(string slot, bool cosmetic, DateTimeOffset now)
    {
        (cosmetic ? Cosmetics : Equipped).Remove(slot);
        UpdatedAt = now;
    }

    public void SetCompanion(Guid? itemId, DateTimeOffset now)
    {
        Companion = itemId;
        UpdatedAt = now;
    }

    public void SetShowGear(bool show, DateTimeOffset now)
    {
        ShowGear = show;
        UpdatedAt = now;
    }

    /// <summary>Drops any reference to an item that left the inventory.</summary>
    public void Forget(Guid itemId, DateTimeOffset now)
    {
        foreach (var k in Equipped.Where(kv => kv.Value == itemId).Select(kv => kv.Key).ToList()) Equipped.Remove(k);
        foreach (var k in Cosmetics.Where(kv => kv.Value == itemId).Select(kv => kv.Key).ToList()) Cosmetics.Remove(k);
        if (Companion == itemId) Companion = null;
        UpdatedAt = now;
    }

    public bool Uses(Guid itemId) => Equipped.ContainsValue(itemId) || Cosmetics.ContainsValue(itemId) || Companion == itemId;
}

/// <summary>J4 — a used consumable. Timed effects count against the limit until they end.</summary>
public class ActiveEffect
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string ItemKey { get; private set; } = string.Empty;
    public EffectType Type { get; private set; }
    public double Amount { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }

    private ActiveEffect() { }

    public static ActiveEffect Create(Guid userId, string itemKey, ConsumableEffect e, DateTimeOffset now) => new()
    {
        UserId = userId, ItemKey = itemKey, Type = e.Type, Amount = e.Amount, StartsAt = now,
        EndsAt = e.IsTimed ? now.AddHours(e.Hours) : now,
    };

    public bool IsActive(DateTimeOffset now) => now >= StartsAt && now < EndsAt;
}

public static class WalletReasons
{
    public const string Purchase = "purchase";
    public const string Sale = "sale";
    public const string Enhance = "enhance";
    public const string Chest = "chest";
    public const string Admin = "admin";
    public const string ClassChange = "class";
    /// <summary>Stage 10 — founding a guild (D2).</summary>
    public const string Guild = "guild";

    public static readonly IReadOnlyList<string> All = [Purchase, Sale, Enhance, Chest, Admin, ClassChange, Guild];
}

/// <summary>
/// E1 — every gold or diamond movement that is not a reward grant. The wallet is the sum of reward grants, workout gold
/// and these rows, so it can always be rebuilt and audited (P3).
/// </summary>
public class WalletTransaction
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public long Gold { get; private set; }
    public long Diamonds { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    /// <summary>Offer, item or chest key.</summary>
    public string Ref { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    /// <summary>User's local day, for daily purchase limits.</summary>
    public DateOnly Day { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private WalletTransaction() { }

    public static WalletTransaction Create(Guid userId, long gold, long diamonds, string reason, string reference, int quantity, DateOnly day,
        DateTimeOffset now) => new()
    {
        UserId = userId, Gold = gold, Diamonds = diamonds, Reason = reason, Ref = reference, Quantity = quantity, Day = day, CreatedAt = now,
    };
}

/// <summary>Items of a reward grant are handed out once, even if the grant is recalculated later.</summary>
public class ItemDelivery
{
    public Guid UserId { get; private set; }
    public string GrantIdentity { get; private set; } = string.Empty;
    public DateTimeOffset DeliveredAt { get; private set; }

    private ItemDelivery() { }

    public static ItemDelivery Create(Guid userId, string identity, DateTimeOffset now) =>
        new() { UserId = userId, GrantIdentity = identity, DeliveredAt = now };
}
