using AwakenFit.Application.Economy;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 7 — the signed-in user's inventory: gear (C1), cosmetics (C4), pets (C5), potions (J4), chests (C2), enhancement (C3).</summary>
[Route("api/me/inventory")]
public sealed class InventoryController(IEconomyService economy) : UserControllerBase
{
    /// <summary>Items, worn gear, set progress (K3), running effects and the wallet (E1).</summary>
    [HttpGet]
    public Task<InventoryDto> Get(CancellationToken ct) => economy.GetInventoryAsync(ct);

    /// <summary>The collection book: every item in the game, marked when the user has held it.</summary>
    [HttpGet("/api/me/collection")]
    public Task<CollectionDto> Collection(CancellationToken ct) => economy.GetCollectionAsync(ct);

    /// <summary>Wears equipment, a cosmetic or a pet; the slot comes from the item.</summary>
    [HttpPost("equip")]
    public Task<InventoryDto> Equip(EquipRequest request, CancellationToken ct) => economy.EquipAsync(request.ItemId, ct);

    [HttpPost("unequip")]
    public Task<InventoryDto> Unequip(UnequipRequest request, CancellationToken ct) => economy.UnequipAsync(request, ct);

    [HttpPut("companion")]
    public Task<InventoryDto> Companion(CompanionRequest request, CancellationToken ct) => economy.SetCompanionAsync(request.ItemId, ct);

    /// <summary>C4 — show or hide the gear's look (stats stay).</summary>
    [HttpPut("show-gear")]
    public Task<InventoryDto> ShowGear(ShowGearRequest request, CancellationToken ct) => economy.SetShowGearAsync(request.Show, ct);

    /// <summary>J4 — uses one consumable.</summary>
    [HttpPost("{itemId:guid}/use")]
    public Task<InventoryDto> Use(Guid itemId, CancellationToken ct) => economy.UseAsync(itemId, ct);

    [HttpPost("{itemId:guid}/sell")]
    public Task<InventoryDto> Sell(Guid itemId, SellRequest request, CancellationToken ct) => economy.SellAsync(itemId, request.Quantity, ct);

    /// <summary>C2 — opens one chest; the rolls happen on the server.</summary>
    [HttpPost("{itemId:guid}/open")]
    public Task<ChestResultDto> Open(Guid itemId, CancellationToken ct) => economy.OpenChestAsync(itemId, ct);

    /// <summary>C3 — one enhancement attempt with the odds shown beforehand.</summary>
    [HttpPost("{itemId:guid}/enhance")]
    public Task<EnhanceResultDto> Enhance(Guid itemId, CancellationToken ct) => economy.EnhanceAsync(itemId, ct);

    /// <summary>K4 — stat changes and look of an item before buying or wearing it.</summary>
    [HttpPost("preview")]
    public Task<PreviewDto> Preview(PreviewRequest request, CancellationToken ct) => economy.PreviewAsync(request, ct);

    /// <summary>C2 — drop odds of a chest for this user (LUK included).</summary>
    [HttpGet("/api/chests/{itemKey}/odds")]
    public Task<ChestOddsDto> Odds(string itemKey, CancellationToken ct) => economy.GetChestOddsAsync(itemKey, ct);
}

/// <summary>E2 — the market with its daily rotation.</summary>
[Route("api/market")]
public sealed class MarketController(IEconomyService economy) : UserControllerBase
{
    [HttpGet]
    public Task<MarketDto> Get(CancellationToken ct) => economy.GetMarketAsync(ct);

    [HttpPost("{offerKey}/buy")]
    public Task<InventoryDto> Buy(string offerKey, BuyRequest request, CancellationToken ct) => economy.BuyAsync(offerKey, request.Count, ct);
}

/// <summary>Stage 7 admin: economy balance, the P3 dashboard and per-user inventory tools. All changes are audited.</summary>
[Authorize(Roles = Roles.Admin)]
[Route("api/admin/economy")]
public sealed class AdminEconomyController(IEconomyService economy) : Admin.AdminControllerBase
{
    [HttpGet("dashboard")]
    public Task<EconomyDashboardDto> Dashboard(CancellationToken ct) => economy.GetDashboardAsync(ct);

    [HttpGet("balance")]
    public Task<EconomyBalance> Balance(CancellationToken ct) => economy.GetBalanceAsync(ct);

    [HttpPut("balance")]
    public Task<EconomyBalance> SaveBalance(EconomyBalance balance, CancellationToken ct) => economy.SaveBalanceAsync(balance, ct);

    [HttpGet("balance/defaults")]
    public EconomyBalance Factory() => new();

    [HttpGet("/api/admin/users/{id:guid}/inventory")]
    public Task<InventoryDto> Inventory(Guid id, CancellationToken ct) => economy.AdminGetInventoryAsync(id, ct);

    [HttpPost("/api/admin/users/{id:guid}/inventory")]
    public Task<InventoryDto> Give(Guid id, AdminGiveItemRequest request, CancellationToken ct) => economy.AdminGiveAsync(id, request, ct);

    [HttpDelete("/api/admin/users/{id:guid}/inventory/{itemId:guid}")]
    public Task<InventoryDto> Remove(Guid id, Guid itemId, CancellationToken ct) => economy.AdminRemoveAsync(id, itemId, ct);

    /// <summary>Adds (or with negative numbers removes) gold and diamonds.</summary>
    [HttpPost("/api/admin/users/{id:guid}/wallet")]
    public Task<InventoryDto> Wallet(Guid id, AdminWalletRequest request, CancellationToken ct) => economy.AdminWalletAsync(id, request, ct);
}
