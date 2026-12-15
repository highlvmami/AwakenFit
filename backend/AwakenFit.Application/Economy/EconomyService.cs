using System.Collections.Concurrent;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Motivation;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Economy;

public interface IEconomyService
{
    Task<InventoryDto> GetInventoryAsync(CancellationToken ct = default);
    /// <summary>Every item of the game, with whether this user has ever held it (in the bag now, or sold later).</summary>
    Task<CollectionDto> GetCollectionAsync(CancellationToken ct = default);
    Task<InventoryDto> EquipAsync(Guid itemId, CancellationToken ct = default);
    Task<InventoryDto> UnequipAsync(UnequipRequest request, CancellationToken ct = default);
    Task<InventoryDto> SetCompanionAsync(Guid? itemId, CancellationToken ct = default);
    Task<InventoryDto> SetShowGearAsync(bool show, CancellationToken ct = default);
    Task<InventoryDto> UseAsync(Guid itemId, CancellationToken ct = default);
    Task<InventoryDto> SellAsync(Guid itemId, int quantity, CancellationToken ct = default);
    Task<ChestOddsDto> GetChestOddsAsync(string itemKey, CancellationToken ct = default);
    Task<ChestResultDto> OpenChestAsync(Guid itemId, CancellationToken ct = default);
    Task<EnhanceResultDto> EnhanceAsync(Guid itemId, CancellationToken ct = default);
    Task<PreviewDto> PreviewAsync(PreviewRequest request, CancellationToken ct = default);
    Task<MarketDto> GetMarketAsync(CancellationToken ct = default);
    Task<InventoryDto> BuyAsync(string offerKey, int count, CancellationToken ct = default);

    Task<InventoryDto> AdminGetInventoryAsync(Guid userId, CancellationToken ct = default);
    Task<InventoryDto> AdminGiveAsync(Guid userId, AdminGiveItemRequest request, CancellationToken ct = default);
    Task<InventoryDto> AdminRemoveAsync(Guid userId, Guid itemId, CancellationToken ct = default);
    Task<InventoryDto> AdminWalletAsync(Guid userId, AdminWalletRequest request, CancellationToken ct = default);
    /// <summary>
    /// Stage 13 — one user of a bulk grant: wallet and item are added, <paramref name="beforeSave"/> runs (the job writes its receipt)
    /// and everything is saved together, under the user's wallet lock, so a repeated batch never pays twice.
    /// </summary>
    Task GrantFromJobAsync(Guid userId, Domain.Operations.BulkGrant job, Action beforeSave, CancellationToken ct = default);
    Task<EconomyDashboardDto> GetDashboardAsync(CancellationToken ct = default);
    Task<EconomyBalance> GetBalanceAsync(CancellationToken ct = default);
    Task<EconomyBalance> SaveBalanceAsync(EconomyBalance balance, CancellationToken ct = default);
}

/// <summary>
/// Stage 7 — equipment, inventory, market, chests, enhancement, consumables and pets (C1–C5, E1, E2, J4, K3, K4, P3).
/// Every price, roll and balance check happens here; the client only shows the result.
/// </summary>
public sealed class EconomyService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IContentService content,
    IProgressionService progression,
    IGearService gear,
    IAuditService audit) : IEconomyService
{
    /// <summary>One wallet change at a time per user (the app runs as a single instance).</summary>
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Locks = new();

    private static async Task<T> Locked<T>(Guid uid, Func<Task<T>> work, CancellationToken ct)
    {
        var gate = Locks.GetOrAdd(uid, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try { return await work(); }
        finally { gate.Release(); }
    }

    // ------------------------------------------------------------------------------------------------ inventory

    public Task<InventoryDto> GetInventoryAsync(CancellationToken ct = default) => BuildAsync(user.RequireUserId(), ct);

    public async Task<CollectionDto> GetCollectionAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var catalog = await gear.CatalogAsync(ct);
        var held = await db.InventoryItems.AsNoTracking().Where(i => i.UserId == uid).Select(i => i.ItemKey).ToListAsync(ct);
        var sold = await db.WalletTransactions.AsNoTracking().Where(t => t.UserId == uid && t.Reason == WalletReasons.Sale).Select(t => t.Ref).Distinct().ToListAsync(ct);
        var owned = new HashSet<string>(held.Concat(sold));
        var items = catalog.OrderBy(c => c.Value.Kind).ThenByDescending(c => c.Value.Rarity).ThenBy(c => c.Value.Value)
            .Select(c => new CollectionEntryDto(ItemDto.From(c.Key, c.Value), owned.Contains(c.Key))).ToList();
        return new CollectionDto(items, items.Count(i => i.Owned));
    }

    public Task<InventoryDto> AdminGetInventoryAsync(Guid userId, CancellationToken ct = default) => BuildAsync(userId, ct);

    private async Task<InventoryDto> BuildAsync(Guid uid, CancellationToken ct)
    {
        var p = await progression.GetForUserAsync(uid, ct);
        var b = await settings.GetEconomyAsync(ct);
        var state = await gear.ReadAsync(uid, p.TotalXp, ct);
        var sets = await gear.SetsAsync(ct);
        var lb = (await settings.GetGameBalanceAsync(ct)).Leveling;
        var stones = state.Items.Where(i => i.ItemKey == b.StoneItem).Sum(i => i.Quantity);
        var loadout = state.Loadout;

        var entries = state.Items.OrderByDescending(i => i.AcquiredAt).Select(i =>
        {
            state.Catalog.TryGetValue(i.ItemKey, out var spec);
            string? Slot(Dictionary<string, Guid>? map) => map?.FirstOrDefault(kv => kv.Value == i.Id).Key;
            var next = spec?.Enhanceable == true ? Enhancement.Next(i.Enhancement, spec.Rarity, b) : null;
            return new InventoryEntryDto(i.Id, i.ItemKey, i.Quantity, i.Enhancement, Slot(loadout?.Equipped), Slot(loadout?.Cosmetics),
                loadout?.Companion == i.Id,
                spec?.Kind == ItemKind.Companion ? Gear.CompanionLevel(p.TotalXp, i.CompanionXpStart, lb) : null,
                spec?.Stats.ToDictionary(kv => kv.Key, kv => Gear.EnhancedStat(kv.Value, i.Enhancement, b)) ?? new(),
                spec?.Bonuses.ToDictionary(kv => kv.Key, kv => Gear.EnhancedBonus(kv.Value, i.Enhancement, b)) ?? new(),
                next is null ? null : new EnhanceCostDto(next.Target, next.Chance, next.Gold, next.Stones, stones),
                spec is { Sellable: true } ? Market.SellPrice(spec, 1, b) : 0, i.AcquiredAt);
        }).ToList();

        // Catalog: owned items plus every piece of a set the user has started.
        var keys = state.Items.Select(i => i.ItemKey).ToHashSet();
        var setDtos = new List<GearSetDto>();
        foreach (var setKey in keys.Select(k => state.Catalog.TryGetValue(k, out var s) ? s.Set : null).Where(s => s is not null).Distinct().ToList())
        {
            if (!sets.TryGetValue(setKey!, out var set)) continue;
            var progress = state.Totals.Sets.FirstOrDefault(s => s.Key == setKey);
            setDtos.Add(new GearSetDto(setKey!, set.Name, set.Pieces, set.Tiers, progress?.Equipped ?? 0, progress?.ActiveTiers ?? []));
            keys.UnionWith(set.Pieces);
        }
        var catalog = keys.Where(state.Catalog.ContainsKey).ToDictionary(k => k, k => ItemDto.From(k, state.Catalog[k]));
        var now = clock.UtcNow;
        var effects = await db.ActiveEffects.AsNoTracking().Where(e => e.UserId == uid && e.EndsAt > now).OrderBy(e => e.EndsAt)
            .Select(e => new ItemEffectDto(e.Id, e.ItemKey, e.Type, e.Amount, e.StartsAt, e.EndsAt)).ToListAsync(ct);

        return new InventoryDto(p.Gold, p.Diamonds, p.Level, entries, catalog,
            new LoadoutDto(loadout?.Equipped ?? new(), loadout?.Cosmetics ?? new(), loadout?.Companion, loadout?.ShowGear ?? true),
            setDtos, effects, b.MaxActiveEffects, state.Companion, state.Looks);
    }

    private async Task<(InventoryItem Row, ItemSpec Spec)> OwnedAsync(Guid uid, Guid itemId, CancellationToken ct)
    {
        var row = await db.InventoryItems.FirstOrDefaultAsync(i => i.Id == itemId && i.UserId == uid, ct)
                  ?? throw new NotFoundException("Item not found");
        var catalog = await gear.CatalogAsync(ct);
        if (!catalog.TryGetValue(row.ItemKey, out var spec)) throw new DomainException("This item is no longer available", "ITEM_UNKNOWN");
        return (row, spec);
    }

    private async Task<UserLoadout> LoadoutAsync(Guid uid, CancellationToken ct)
    {
        var loadout = await db.UserLoadouts.FirstOrDefaultAsync(l => l.UserId == uid, ct);
        if (loadout is not null) return loadout;
        loadout = UserLoadout.Create(uid, clock.UtcNow);
        db.UserLoadouts.Add(loadout);
        return loadout;
    }

    private static void RequireLevel(ItemSpec spec, int level)
    {
        if (level < spec.MinLevel) throw new DomainException($"Needs level {spec.MinLevel}", "ITEM_LEVEL");
    }

    public async Task<InventoryDto> EquipAsync(Guid itemId, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var (row, spec) = await OwnedAsync(uid, itemId, ct);
        var level = (await progression.GetForUserAsync(uid, ct)).Level;
        RequireLevel(spec, level);
        var loadout = await LoadoutAsync(uid, ct);
        switch (spec.Kind)
        {
            case ItemKind.Equipment: loadout.Equip(spec.Slot!, row.Id, false, clock.UtcNow); break;
            case ItemKind.Cosmetic: loadout.Equip(spec.Slot!, row.Id, true, clock.UtcNow); break;
            case ItemKind.Companion: loadout.SetCompanion(row.Id, clock.UtcNow); break;
            default: throw new DomainException("This item cannot be worn", "ITEM_NOT_WEARABLE");
        }
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    public async Task<InventoryDto> UnequipAsync(UnequipRequest request, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        if (!EquipSlots.IsKnown(request.Slot)) throw new DomainException("Unknown slot", "ITEM_INVALID");
        var loadout = await LoadoutAsync(uid, ct);
        loadout.Unequip(request.Slot, request.Cosmetic, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    public async Task<InventoryDto> SetCompanionAsync(Guid? itemId, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        if (itemId is { } id) return await EquipAsync(id, ct);
        var loadout = await LoadoutAsync(uid, ct);
        loadout.SetCompanion(null, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    public async Task<InventoryDto> SetShowGearAsync(bool show, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var loadout = await LoadoutAsync(uid, ct);
        loadout.SetShowGear(show, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    // ------------------------------------------------------------------------------------------------ consumables (J4)

    public Task<InventoryDto> UseAsync(Guid itemId, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var (row, spec) = await OwnedAsync(uid, itemId, ct);
            if (spec.Effect is not { } effect) throw new DomainException("This item cannot be used", "ITEM_NOT_USABLE");
            RequireLevel(spec, (await progression.GetForUserAsync(uid, ct)).Level);
            if (effect.Type is EffectType.HpPotion or EffectType.MpPotion)
                throw new DomainException("HP and MP potions are used in battle", "ITEM_COMBAT_ONLY");

            var now = clock.UtcNow;
            var b = await settings.GetEconomyAsync(ct);
            if (effect.IsTimed)
            {
                var active = await db.ActiveEffects.Where(e => e.UserId == uid && e.EndsAt > now).ToListAsync(ct);
                if (active.Any(e => e.Type == effect.Type)) throw new DomainException("An effect of this kind is already running", "EFFECT_ACTIVE");
                if (active.Count >= b.MaxActiveEffects) throw new DomainException("Too many effects are active", "EFFECT_LIMIT");
            }
            if (row.Take(1)) db.InventoryItems.Remove(row);
            db.ActiveEffects.Add(ActiveEffect.Create(uid, row.ItemKey, effect, now));
            await db.SaveChangesAsync(ct);
            // A shield may save yesterday's streak; recompute so the streak shows it at once.
            if (effect.Type == EffectType.StreakShield) await progression.RebuildAsync(uid, now.AddDays(-2), ct);
            return await BuildAsync(uid, ct);
        }, ct);
    }

    // ------------------------------------------------------------------------------------------------ selling

    public Task<InventoryDto> SellAsync(Guid itemId, int quantity, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var (row, spec) = await OwnedAsync(uid, itemId, ct);
            if (!spec.Sellable || spec.Value <= 0) throw new DomainException("This item cannot be sold", "ITEM_NOT_SELLABLE");
            var loadout = await db.UserLoadouts.FirstOrDefaultAsync(l => l.UserId == uid, ct);
            if (loadout?.Uses(row.Id) == true) throw new DomainException("Take the item off first", "ITEM_IN_USE");
            var b = await settings.GetEconomyAsync(ct);
            var gold = Market.SellPrice(spec, quantity, b);
            if (row.Take(quantity)) db.InventoryItems.Remove(row);
            await ChangeWalletAsync(uid, gold, 0, WalletReasons.Sale, row.ItemKey, quantity, ct);
            await db.SaveChangesAsync(ct);
            return await BuildAsync(uid, ct);
        }, ct);
    }

    // ------------------------------------------------------------------------------------------------ chests (C2)

    public async Task<ChestOddsDto> GetChestOddsAsync(string itemKey, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var catalog = await gear.CatalogAsync(ct);
        if (!catalog.TryGetValue(itemKey, out var spec) || spec.Drops is not { } table) throw new NotFoundException("Chest not found");
        var luck = await LootChanceAsync(uid, ct);
        var b = await settings.GetEconomyAsync(ct);
        var odds = Loot.Chances(table, k => catalog.TryGetValue(k, out var s) ? s.Rarity : Rarity.Common, luck, b)
            .Select(o => new DropOddsDto(o.Item, catalog.TryGetValue(o.Item, out var s) ? s.Name : new(o.Item), s?.Icon ?? "❔", o.Rarity, o.Percent, o.Min, o.Max))
            .OrderByDescending(o => o.Rarity).ToList();
        return new ChestOddsDto(itemKey, table.Rolls, table.GoldMin, table.GoldMax, table.DiamondsMin, table.DiamondsMax, luck, odds);
    }

    public Task<ChestResultDto> OpenChestAsync(Guid itemId, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var (row, spec) = await OwnedAsync(uid, itemId, ct);
            if (spec.Drops is not { } table) throw new DomainException("This item is not a chest", "ITEM_NOT_CHEST");
            var p = await progression.GetForUserAsync(uid, ct);
            RequireLevel(spec, p.Level);
            var catalog = await gear.CatalogAsync(ct);
            var b = await settings.GetEconomyAsync(ct);
            var luck = DerivedValue(p, "lootChance");
            Rarity RarityOf(string k) => catalog.TryGetValue(k, out var s) ? s.Rarity : Rarity.Common;
            var opening = Loot.Open(table, RarityOf, luck, b, Random.Shared.Next());

            if (row.Take(1)) db.InventoryItems.Remove(row);
            foreach (var drop in opening.Items.Where(d => catalog.ContainsKey(d.Item)))
                await gear.AddAsync(uid, drop.Item, drop.Quantity, "chest", p.TotalXp, ct);
            if (opening.Gold != 0 || opening.Diamonds != 0)
                await ChangeWalletAsync(uid, opening.Gold, opening.Diamonds, WalletReasons.Chest, row.ItemKey, 1, ct);
            await db.SaveChangesAsync(ct);

            var drops = opening.Items.Where(d => catalog.ContainsKey(d.Item)).Select(d => new DropDto(d.Item, d.Quantity, RarityOf(d.Item))).ToList();
            var best = drops.Count == 0 ? Rarity.Common : drops.Max(d => d.Rarity);
            return new ChestResultDto(row.ItemKey, opening.Gold, opening.Diamonds, drops, best, await BuildAsync(uid, ct));
        }, ct);
    }

    // ------------------------------------------------------------------------------------------------ enhancement (C3)

    public Task<EnhanceResultDto> EnhanceAsync(Guid itemId, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var (row, spec) = await OwnedAsync(uid, itemId, ct);
            if (!spec.Enhanceable) throw new DomainException("Only equipment can be enhanced", "ITEM_NOT_ENHANCEABLE");
            var b = await settings.GetEconomyAsync(ct);
            var cost = Enhancement.Next(row.Enhancement, spec.Rarity, b) ?? throw new DomainException("Already at the highest level", "ENHANCE_MAX");
            var stones = await db.InventoryItems.FirstOrDefaultAsync(i => i.UserId == uid && i.ItemKey == b.StoneItem, ct);
            if (cost.Stones > 0 && (stones?.Quantity ?? 0) < cost.Stones) throw new DomainException("Not enough enhancement stones", "ENHANCE_STONES");
            await ChangeWalletAsync(uid, -cost.Gold, 0, WalletReasons.Enhance, row.ItemKey, cost.Target, ct);
            if (cost.Stones > 0 && stones!.Take(cost.Stones)) db.InventoryItems.Remove(stones);
            var success = Enhancement.Succeeds(cost, Random.Shared.NextDouble());
            if (success) row.SetEnhancement(cost.Target, b.MaxEnhance);
            await db.SaveChangesAsync(ct);
            return new EnhanceResultDto(success, row.Enhancement, cost.Chance, cost.Gold, cost.Stones, await BuildAsync(uid, ct));
        }, ct);
    }

    // ------------------------------------------------------------------------------------------------ preview (K4)

    public async Task<PreviewDto> PreviewAsync(PreviewRequest request, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var catalog = await gear.CatalogAsync(ct);
        if (!catalog.TryGetValue(request.ItemKey, out var spec)) throw new NotFoundException("Item not found");
        var p = await progression.GetForUserAsync(uid, ct);
        var state = await gear.ReadAsync(uid, p.TotalXp, ct);
        var b = await settings.GetEconomyAsync(ct);
        var gb = await settings.GetGameBalanceAsync(ct);
        var look = spec.Look is { } l && spec.Slot is not null ? new LookOverride(l.Part, l.Color, request.ItemKey, spec.Kind == ItemKind.Cosmetic) : null;
        if (spec.Kind != ItemKind.Equipment) return new PreviewDto(request.ItemKey, spec.Slot, [], [], look);

        var after = gear.WithItem(state, request.ItemKey, Math.Clamp(request.Enhancement, 0, b.MaxEnhance), await gear.SetsAsync(ct), b);
        int Of(IReadOnlyDictionary<string, int> d, string c) => d.TryGetValue(c, out var v) ? v : 0;
        var beforeStats = p.Stats.ToDictionary(s => s.Code, s => s.Total);
        var afterStats = p.Stats.ToDictionary(s => s.Code, s => Math.Max(0,
            s.Total - s.Equipment - s.Companion + Of(after.EquipmentStats, s.Code) + Of(after.CompanionStats, s.Code)));
        var derivedBefore = p.Derived.ToDictionary(d => d.Key, d => d.Value);
        var derivedAfter = DerivedStats.Compute(afterStats, p.Level, gb.Derived, after.Bonuses).ToDictionary(d => d.Key, d => d.Value);
        var stats = StatMap.Codes.Select(c => new StatLineDto(c, beforeStats.GetValueOrDefault(c), afterStats.GetValueOrDefault(c)))
            .Where(x => Math.Abs(x.After - x.Before) > 1e-9).ToList();
        var derived = derivedAfter.Select(kv => new StatLineDto(kv.Key, derivedBefore.GetValueOrDefault(kv.Key), kv.Value))
            .Where(x => Math.Abs(x.After - x.Before) > 1e-6).ToList();
        return new PreviewDto(request.ItemKey, spec.Slot, stats, derived, look);
    }

    // ------------------------------------------------------------------------------------------------ market (E2)

    public async Task<MarketDto> GetMarketAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var p = await progression.GetForUserAsync(uid, ct);
        var (day, resetsAt) = await DayAsync(uid, ct);
        var b = await settings.GetEconomyAsync(ct);
        var offers = await content.ActiveAsync<OfferSpec>(ContentTypes.Offer, ct);
        var catalog = await gear.CatalogAsync(ct);
        var rotation = Market.Rotation(offers.Where(o => o.Spec.Kind == OfferKind.Rotation && catalog.ContainsKey(o.Spec.Item))
            .Select(o => (o.Key, o.Spec.Weight)).ToList(), day, b.RotationSize).ToHashSet();
        var bought = await db.WalletTransactions.AsNoTracking().Where(t => t.UserId == uid && t.Day == day && t.Reason == WalletReasons.Purchase)
            .GroupBy(t => t.Ref).Select(g => new { g.Key, Count = g.Sum(t => t.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var owned = (await db.InventoryItems.AsNoTracking().Where(i => i.UserId == uid).Select(i => i.ItemKey).ToListAsync(ct)).ToHashSet();
        var discount = DerivedValue(p, "marketDiscount");
        var rankIdx = HunterRanks.Index(await db.UserCombats.AsNoTracking().Where(x => x.UserId == uid).Select(x => x.Rank).FirstOrDefaultAsync(ct));

        OfferDto Dto(Content<OfferSpec> o)
        {
            var inRotation = rotation.Contains(o.Key);
            var spec = catalog[o.Spec.Item];
            var price = Market.PriceFor(o.Spec, inRotation, discount, b);
            var basePrice = Market.PriceFor(o.Spec, false, 0, b);
            return new OfferDto(o.Key, ItemDto.From(o.Spec.Item, spec), o.Spec.Quantity, new PriceDto(price.Gold, price.Diamonds),
                new PriceDto(basePrice.Gold, basePrice.Diamonds), inRotation, Limit(o.Spec, inRotation), bought.GetValueOrDefault(o.Key),
                p.Level < o.Spec.MinLevel || rankIdx < HunterRanks.Index(o.Spec.MinRank), o.Spec.MinLevel, o.Spec.Category, owned.Contains(o.Spec.Item),
                o.Spec.MinRank);
        }

        var visible = offers.Where(o => catalog.ContainsKey(o.Spec.Item)).ToList();
        return new MarketDto(day, resetsAt, p.Gold, p.Diamonds, p.Level, discount, b.RotationDiscount,
            visible.Where(o => rotation.Contains(o.Key)).Select(Dto).ToList(),
            visible.Where(o => o.Spec.Kind == OfferKind.Permanent).OrderBy(o => o.SortOrder).Select(Dto).ToList());
    }

    private static int Limit(OfferSpec o, bool inRotation) => o.DailyLimit > 0 ? o.DailyLimit : inRotation ? 1 : 0;

    public Task<InventoryDto> BuyAsync(string offerKey, int count, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        if (count is < 1 or > 20) throw new DomainException("Buy 1-20 at a time", "MARKET_INVALID");
        return Locked(uid, async () =>
        {
            var offers = await content.ActiveAsync<OfferSpec>(ContentTypes.Offer, ct);
            var offer = offers.FirstOrDefault(o => o.Key == offerKey) ?? throw new NotFoundException("Offer not found");
            var catalog = await gear.CatalogAsync(ct);
            if (!catalog.TryGetValue(offer.Spec.Item, out var spec)) throw new DomainException("This item is no longer sold", "ITEM_UNKNOWN");
            var p = await progression.GetForUserAsync(uid, ct);
            if (p.Level < offer.Spec.MinLevel) throw new DomainException($"Unlocks at level {offer.Spec.MinLevel}", "MARKET_LOCKED");
            var hunterRank = await db.UserCombats.AsNoTracking().Where(x => x.UserId == uid).Select(x => x.Rank).FirstOrDefaultAsync(ct);
            if (HunterRanks.Index(hunterRank) < HunterRanks.Index(offer.Spec.MinRank)) throw new DomainException($"Needs rank {offer.Spec.MinRank}", "MARKET_RANK");
            var (day, _) = await DayAsync(uid, ct);
            var b = await settings.GetEconomyAsync(ct);
            var inRotation = Market.Rotation(offers.Where(o => o.Spec.Kind == OfferKind.Rotation && catalog.ContainsKey(o.Spec.Item))
                .Select(o => (o.Key, o.Spec.Weight)).ToList(), day, b.RotationSize).Contains(offerKey);
            if (offer.Spec.Kind == OfferKind.Rotation && !inRotation) throw new DomainException("This offer is not on sale today", "MARKET_NOT_TODAY");
            var limit = Limit(offer.Spec, inRotation);
            if (limit > 0)
            {
                var already = await db.WalletTransactions.Where(t => t.UserId == uid && t.Day == day && t.Reason == WalletReasons.Purchase && t.Ref == offerKey)
                    .SumAsync(t => t.Quantity, ct);
                if (already + count > limit) throw new DomainException("Daily limit reached for this offer", "MARKET_LIMIT");
            }
            if (spec.Kind == ItemKind.Companion
                && (count > 1 || await db.InventoryItems.AnyAsync(i => i.UserId == uid && i.ItemKey == offer.Spec.Item, ct)))
                throw new DomainException("You already have this companion", "MARKET_OWNED");

            var price = Market.PriceFor(offer.Spec, inRotation, DerivedValue(p, "marketDiscount"), b);
            await ChangeWalletAsync(uid, -price.Gold * count, -price.Diamonds * count, WalletReasons.Purchase, offerKey, count, ct);
            await gear.AddAsync(uid, offer.Spec.Item, offer.Spec.Quantity * count, "shop", p.TotalXp, ct);
            await db.SaveChangesAsync(ct);
            return await BuildAsync(uid, ct);
        }, ct);
    }

    // ------------------------------------------------------------------------------------------------ admin

    public async Task<InventoryDto> AdminGiveAsync(Guid userId, AdminGiveItemRequest request, CancellationToken ct = default)
    {
        if (request.Quantity is < 1 or > 99) throw new DomainException("Quantity must be 1-99", "ITEM_INVALID");
        var p = await progression.GetForUserAsync(userId, ct);
        await gear.AddAsync(userId, request.ItemKey, request.Quantity, "admin", p.TotalXp, ct);
        audit.Record(AuditActions.ItemGranted, "Inventory", userId.ToString(), null, new { request.ItemKey, request.Quantity, request.Reason });
        await db.SaveChangesAsync(ct);
        return await BuildAsync(userId, ct);
    }

    public async Task<InventoryDto> AdminRemoveAsync(Guid userId, Guid itemId, CancellationToken ct = default)
    {
        var row = await db.InventoryItems.FirstOrDefaultAsync(i => i.Id == itemId && i.UserId == userId, ct) ?? throw new NotFoundException("Item not found");
        (await db.UserLoadouts.FirstOrDefaultAsync(l => l.UserId == userId, ct))?.Forget(row.Id, clock.UtcNow);
        db.InventoryItems.Remove(row);
        audit.Record(AuditActions.ItemRemoved, "Inventory", userId.ToString(), new { row.ItemKey, row.Quantity, row.Enhancement }, null);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(userId, ct);
    }

    public Task<InventoryDto> AdminWalletAsync(Guid userId, AdminWalletRequest request, CancellationToken ct = default)
    {
        if (request.Gold == 0 && request.Diamonds == 0) throw new DomainException("Nothing to change", "WALLET_INVALID");
        if (Math.Abs(request.Gold) > 10_000_000 || Math.Abs(request.Diamonds) > 100_000) throw new DomainException("Amount is too large", "WALLET_INVALID");
        return Locked(userId, async () =>
        {
            var p = await db.UserProgress.AsNoTracking().FirstAsync(x => x.UserId == userId, ct);
            await ChangeWalletAsync(userId, request.Gold, request.Diamonds, WalletReasons.Admin, "admin", 1, ct, allowDebt: true);
            audit.Record(AuditActions.WalletAdjusted, "Wallet", userId.ToString(), new { p.Gold, p.Diamonds },
                new { gold = request.Gold, diamonds = request.Diamonds, request.Reason });
            await db.SaveChangesAsync(ct);
            return await BuildAsync(userId, ct);
        }, ct);
    }

    public Task GrantFromJobAsync(Guid userId, Domain.Operations.BulkGrant job, Action beforeSave, CancellationToken ct = default) =>
        Locked(userId, async () =>
        {
            var p = await db.UserProgress.FirstOrDefaultAsync(x => x.UserId == userId, ct);
            if (p is null)
            {
                await progression.GetForUserAsync(userId, ct); // creates the progress row
                p = await db.UserProgress.FirstAsync(x => x.UserId == userId, ct);
            }
            if (job.Gold != 0 || job.Diamonds != 0)
                await ChangeWalletAsync(userId, job.Gold, job.Diamonds, WalletReasons.Admin, job.Reference, 1, ct);
            if (job.ItemKey is { } key) await gear.AddAsync(userId, key, job.ItemQuantity, "admin", p.TotalXp, ct);
            beforeSave();
            await db.SaveChangesAsync(ct);
            return true;
        }, ct);

    public Task<EconomyBalance> GetBalanceAsync(CancellationToken ct = default) => settings.GetEconomyAsync(ct);

    public async Task<EconomyBalance> SaveBalanceAsync(EconomyBalance balance, CancellationToken ct = default)
    {
        var before = await settings.GetEconomyAsync(ct);
        var saved = await settings.UpdateEconomyAsync(balance, ct);
        audit.Record(AuditActions.EconomyUpdated, "Settings", EconomyBalance.SettingKey, before, saved);
        await db.SaveChangesAsync(ct);
        return saved;
    }

    public async Task<EconomyDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var b = await settings.GetEconomyAsync(ct);
        var wallets = await db.UserProgress.AsNoTracking().Select(p => new { p.Gold, p.Diamonds }).ToListAsync(ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = today.AddDays(-13);
        var fromInstant = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var grants = await db.RewardGrants.AsNoTracking().Where(g => g.Day >= from)
            .GroupBy(g => g.Day).Select(g => new { Day = g.Key, Gold = g.Sum(x => x.Gold), Diamonds = g.Sum(x => x.Diamonds) }).ToListAsync(ct);
        var workoutGold = (await db.WorkoutRewards.AsNoTracking().Where(r => r.Counted && r.StartedAt >= fromInstant)
            .Select(r => new { r.StartedAt, r.Gold }).ToListAsync(ct))
            .GroupBy(r => DateOnly.FromDateTime(r.StartedAt.UtcDateTime)).ToDictionary(g => g.Key, g => g.Sum(r => r.Gold));
        var tx = await db.WalletTransactions.AsNoTracking().Where(t => t.CreatedAt >= fromInstant)
            .Select(t => new { t.CreatedAt, t.Gold, t.Diamonds, t.Reason, t.Ref, t.Quantity }).ToListAsync(ct);
        var txByDay = tx.GroupBy(t => DateOnly.FromDateTime(t.CreatedAt.UtcDateTime)).ToDictionary(g => g.Key, g => g.ToList());

        var days = new List<EconomyDayDto>();
        for (var d = from; d <= today; d = d.AddDays(1))
        {
            var g = grants.FirstOrDefault(x => x.Day == d);
            var t = txByDay.GetValueOrDefault(d) ?? [];
            days.Add(new EconomyDayDto(d,
                (g?.Gold ?? 0) + workoutGold.GetValueOrDefault(d) + t.Where(x => x.Gold > 0).Sum(x => x.Gold),
                -t.Where(x => x.Gold < 0).Sum(x => x.Gold),
                (g?.Diamonds ?? 0) + t.Where(x => x.Diamonds > 0).Sum(x => x.Diamonds),
                -t.Where(x => x.Diamonds < 0).Sum(x => x.Diamonds)));
        }
        var top = tx.Where(t => t.Reason == WalletReasons.Purchase).GroupBy(t => t.Ref)
            .Select(g => new TopItemDto(g.Key, g.Sum(t => t.Quantity), -g.Sum(t => t.Gold), -g.Sum(t => t.Diamonds)))
            .OrderByDescending(x => x.Count).Take(10).ToList();
        var spentByReason = tx.Where(t => t.Gold < 0).GroupBy(t => t.Reason).ToDictionary(g => g.Key, g => -g.Sum(t => t.Gold));

        var circulation = wallets.Sum(w => w.Gold);
        var lastWeek = days.TakeLast(7).Sum(d => d.GoldEarned - d.GoldSpent);
        var startOfWeek = circulation - lastWeek;
        var inflation = startOfWeek <= 0 ? 0 : Math.Round((double)lastWeek / startOfWeek * 100, 1);
        var holders = wallets.Where(w => w.Gold > 0).Select(w => w.Gold).OrderBy(x => x).ToList();
        var median = holders.Count == 0 ? 0 : holders.Count % 2 == 1 ? holders[holders.Count / 2] : (holders[holders.Count / 2 - 1] + holders[holders.Count / 2]) / 2.0;
        return new EconomyDashboardDto(circulation, wallets.Sum(w => w.Diamonds), holders.Count,
            holders.Count == 0 ? 0 : Math.Round(holders.Average(), 1), median, days, top, inflation, b.PriceMultiplier, spentByReason);
    }

    // ------------------------------------------------------------------------------------------------ helpers

    /// <summary>Adds a wallet row and updates the cached balance. Spending more than the user has is refused.</summary>
    private async Task ChangeWalletAsync(Guid uid, long gold, long diamonds, string reason, string reference, int quantity, CancellationToken ct,
        bool allowDebt = false)
    {
        var progress = await db.UserProgress.FirstAsync(p => p.UserId == uid, ct);
        if (!allowDebt && (progress.Gold + gold < 0 || progress.Diamonds + diamonds < 0))
            throw new DomainException(progress.Gold + gold < 0 ? "Not enough gold" : "Not enough diamonds", "WALLET_NOT_ENOUGH");
        var (day, _) = await DayAsync(uid, ct);
        db.WalletTransactions.Add(WalletTransaction.Create(uid, gold, diamonds, reason, reference, quantity, day, clock.UtcNow));
        progress.SetWallet(progress.Gold + gold, progress.Diamonds + diamonds);
    }

    private async Task<(DateOnly Day, DateTimeOffset ResetsAt)> DayAsync(Guid uid, CancellationToken ct)
    {
        var tz = await db.UserSettings.AsNoTracking().Where(s => s.UserId == uid).Select(s => s.TimeZoneId).FirstOrDefaultAsync(ct);
        var zone = LocalTime.Zone(tz);
        var now = clock.UtcNow;
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var day = DateOnly.FromDateTime(local.DateTime);
        var nextMidnight = day.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var resets = new DateTimeOffset(nextMidnight, zone.GetUtcOffset(nextMidnight));
        return (day, resets);
    }

    private async Task<double> LootChanceAsync(Guid uid, CancellationToken ct) => DerivedValue(await progression.GetForUserAsync(uid, ct), "lootChance");

    private static double DerivedValue(ProgressDto p, string key) => p.Derived.FirstOrDefault(d => d.Key == key)?.Value ?? 0;
}
