using AwakenFit.Application.Common;
using AwakenFit.Application.Motivation;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Economy;

/// <summary>How a slot looks because of an item (C1 gear or C4 cosmetic).</summary>
public sealed record LookOverride(string Part, string? Color, string ItemKey, bool Cosmetic);

/// <summary>C5 — the pet shown beside the character.</summary>
public sealed record CompanionLook(string ItemKey, string Shape, string Color, int Level, string Stat, int Bonus);

/// <summary>Everything the gear changes for one user.</summary>
public sealed record GearState(
    GearTotals Totals,
    IReadOnlyDictionary<string, LookOverride> Looks,
    CompanionLook? Companion,
    UserLoadout? Loadout,
    IReadOnlyList<InventoryItem> Items,
    IReadOnlyDictionary<string, ItemSpec> Catalog);

public interface IGearService
{
    /// <summary>Reads the user's loadout. <paramref name="totalXp"/> levels the pet.</summary>
    Task<GearState> ReadAsync(Guid userId, long totalXp, CancellationToken ct = default);

    /// <summary>Gear totals as if <paramref name="itemKey"/> (enhanced to <paramref name="enhancement"/>) were worn (K4).</summary>
    GearTotals WithItem(GearState state, string itemKey, int enhancement, IReadOnlyDictionary<string, SetSpec> sets, EconomyBalance b);

    Task<IReadOnlyDictionary<string, ItemSpec>> CatalogAsync(CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, SetSpec>> SetsAsync(CancellationToken ct = default);

    /// <summary>Adds items to the inventory (stacking where the kind allows). Does not save.</summary>
    Task AddAsync(Guid userId, string itemKey, int quantity, string source, long totalXp, CancellationToken ct = default);

    /// <summary>Hands out the items of reward grants that were not delivered yet. Does not save.</summary>
    Task DeliverAsync(Guid userId, IEnumerable<RewardGrant> grants, long totalXp, CancellationToken ct = default);
}

public sealed class GearService(IAppDbContext db, IContentService content, ISystemSettingsService settings, IClock clock) : IGearService
{
    public async Task<IReadOnlyDictionary<string, ItemSpec>> CatalogAsync(CancellationToken ct = default) =>
        (await content.ActiveAsync<ItemSpec>(ContentTypes.Item, ct)).ToDictionary(c => c.Key, c => c.Spec);

    public async Task<IReadOnlyDictionary<string, SetSpec>> SetsAsync(CancellationToken ct = default) =>
        (await content.ActiveAsync<SetSpec>(ContentTypes.Set, ct)).ToDictionary(c => c.Key, c => c.Spec);

    public async Task<GearState> ReadAsync(Guid userId, long totalXp, CancellationToken ct = default)
    {
        var loadout = await db.UserLoadouts.AsNoTracking().FirstOrDefaultAsync(l => l.UserId == userId, ct);
        var items = await db.InventoryItems.AsNoTracking().Where(i => i.UserId == userId).ToListAsync(ct);
        var catalog = await CatalogAsync(ct);
        if (loadout is null) return new GearState(GearTotals.Empty, new Dictionary<string, LookOverride>(), null, null, items, catalog);

        var b = await settings.GetEconomyAsync(ct);
        var lb = (await settings.GetGameBalanceAsync(ct)).Leveling;
        var byId = items.ToDictionary(i => i.Id);
        var equipped = Worn(loadout.Equipped, byId, catalog, ItemKind.Equipment);
        var cosmetics = Worn(loadout.Cosmetics, byId, catalog, ItemKind.Cosmetic);

        CompanionLook? pet = null;
        (CompanionSpec, int)? petBonus = null;
        if (loadout.Companion is { } petId && byId.TryGetValue(petId, out var petRow) && catalog.TryGetValue(petRow.ItemKey, out var petSpec)
            && petSpec.Companion is { } cs)
        {
            var level = Gear.CompanionLevel(totalXp, petRow.CompanionXpStart, lb);
            pet = new CompanionLook(petRow.ItemKey, cs.Shape, cs.Color, level, StatMap.Code(cs.Stat), Gear.CompanionBonus(cs, level));
            petBonus = (cs, level);
        }

        var totals = Gear.Compute(equipped.Select(e => e.Item).ToList(), await SetsAsync(ct), b, petBonus);
        var looks = new Dictionary<string, LookOverride>();
        if (loadout.ShowGear)
            foreach (var e in equipped.Where(e => e.Item.Spec.Look is not null))
                looks[e.Slot] = new LookOverride(e.Item.Spec.Look!.Part, e.Item.Spec.Look.Color, e.Item.Key, false);
        foreach (var c in cosmetics)
            looks[c.Slot] = new LookOverride(c.Item.Spec.Look!.Part, c.Item.Spec.Look.Color, c.Item.Key, true);
        return new GearState(totals, looks, pet, loadout, items, catalog);
    }

    private static List<(string Slot, EquippedItem Item)> Worn(Dictionary<string, Guid> slots, Dictionary<Guid, InventoryItem> byId,
        IReadOnlyDictionary<string, ItemSpec> catalog, ItemKind kind)
    {
        var list = new List<(string, EquippedItem)>();
        foreach (var (slot, id) in slots)
            if (byId.TryGetValue(id, out var row) && catalog.TryGetValue(row.ItemKey, out var spec) && spec.Kind == kind && spec.Slot == slot)
                list.Add((slot, new EquippedItem(row.ItemKey, spec, row.Enhancement)));
        return list;
    }

    public GearTotals WithItem(GearState state, string itemKey, int enhancement, IReadOnlyDictionary<string, SetSpec> sets, EconomyBalance b)
    {
        if (!state.Catalog.TryGetValue(itemKey, out var spec) || spec.Kind != ItemKind.Equipment) return state.Totals;
        var byId = state.Items.ToDictionary(i => i.Id);
        var equipped = state.Loadout is null ? [] : Worn(state.Loadout.Equipped, byId, state.Catalog, ItemKind.Equipment);
        var list = equipped.Where(e => e.Slot != spec.Slot).Select(e => e.Item).Append(new EquippedItem(itemKey, spec, enhancement)).ToList();
        (CompanionSpec, int)? pet = null;
        if (state.Companion is { } c && state.Catalog.TryGetValue(c.ItemKey, out var ps) && ps.Companion is { } cs) pet = (cs, c.Level);
        return Gear.Compute(list, sets, b, pet);
    }

    public async Task AddAsync(Guid userId, string itemKey, int quantity, string source, long totalXp, CancellationToken ct = default)
    {
        var catalog = await CatalogAsync(ct);
        if (!catalog.TryGetValue(itemKey, out var spec)) throw new Domain.DomainException($"Unknown item '{itemKey}'", "ITEM_UNKNOWN");
        var now = clock.UtcNow;
        // J6 — every item ever owned counts in the codex.
        if (!db.CodexEntries.Local.Any(c => c.UserId == userId && c.Kind == Domain.Combat.CodexKinds.Item && c.Key == itemKey)
            && !await db.CodexEntries.AnyAsync(c => c.UserId == userId && c.Kind == Domain.Combat.CodexKinds.Item && c.Key == itemKey, ct))
            db.CodexEntries.Add(Domain.Combat.CodexEntry.Create(userId, Domain.Combat.CodexKinds.Item, itemKey, now));
        if (spec.Stackable)
        {
            var row = db.InventoryItems.Local.FirstOrDefault(i => i.UserId == userId && i.ItemKey == itemKey)
                      ?? await db.InventoryItems.FirstOrDefaultAsync(i => i.UserId == userId && i.ItemKey == itemKey, ct);
            if (row is not null) { row.Add(quantity); return; }
            db.InventoryItems.Add(InventoryItem.Create(userId, itemKey, quantity, source, now));
            return;
        }
        for (var i = 0; i < quantity; i++)
            db.InventoryItems.Add(InventoryItem.Create(userId, itemKey, 1, source, now, spec.Kind == ItemKind.Companion ? totalXp : 0));
    }

    public async Task DeliverAsync(Guid userId, IEnumerable<RewardGrant> grants, long totalXp, CancellationToken ct = default)
    {
        var pending = grants.Where(g => g.Items.Count > 0).ToList();
        if (pending.Count == 0) return;
        var done = (await db.ItemDeliveries.AsNoTracking().Where(d => d.UserId == userId).Select(d => d.GrantIdentity).ToListAsync(ct)).ToHashSet();
        var catalog = await CatalogAsync(ct);
        var now = clock.UtcNow;
        foreach (var g in pending.Where(g => !done.Contains(g.Identity)))
        {
            foreach (var (key, qty) in g.Items.Where(kv => catalog.ContainsKey(kv.Key)))
                await AddAsync(userId, key, qty, "reward", totalXp, ct);
            db.ItemDeliveries.Add(ItemDelivery.Create(userId, g.Identity, now));
            done.Add(g.Identity);
        }
    }
}
