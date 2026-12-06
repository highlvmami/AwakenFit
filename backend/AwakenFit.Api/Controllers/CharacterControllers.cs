using AwakenFit.Application.Character;
using AwakenFit.Domain.Character;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 6 — the signed-in user's 3D character, its parts catalogue and saved looks (K5).</summary>
[Route("api/me/character")]
public sealed class CharacterController(ICharacterService characters) : UserControllerBase
{
    /// <summary>Appearance, saved looks, visual state (H2, K1, K2) and every part with its unlock state.</summary>
    [HttpGet]
    public Task<CharacterDto> Get(CancellationToken ct) => characters.GetMineAsync(ct);

    [HttpPut]
    public Task<CharacterDto> Save(CharacterAppearance appearance, CancellationToken ct) => characters.SaveAsync(appearance, ct);

    /// <summary>K5 — saves the current appearance into a slot.</summary>
    [HttpPut("looks/{slot:int}")]
    public Task<CharacterDto> SaveLook(int slot, SaveLookRequest request, CancellationToken ct) => characters.SaveLookAsync(slot, request, ct);

    [HttpPost("looks/{slot:int}/apply")]
    public Task<CharacterDto> ApplyLook(int slot, CancellationToken ct) => characters.ApplyLookAsync(slot, ct);

    [HttpDelete("looks/{slot:int}")]
    public Task<CharacterDto> DeleteLook(int slot, CancellationToken ct) => characters.DeleteLookAsync(slot, ct);

    /// <summary>C6 — another hunter's character showcase (respects profile visibility).</summary>
    [HttpGet("/api/characters/{userName}")]
    public Task<ShowcaseDto> Showcase(string userName, CancellationToken ct) => characters.GetShowcaseAsync(userName, ct);
}

/// <summary>Stage 6 admin: how training shows on the character, and per-user character tools.</summary>
[Authorize(Roles = Roles.Admin)]
[Route("api/admin/settings/character-visuals")]
public sealed class AdminCharacterController(ICharacterService characters) : Admin.AdminControllerBase
{
    [HttpGet]
    public Task<CharacterVisualSettings> Get(CancellationToken ct) => characters.GetVisualSettingsAsync(ct);

    [HttpPut]
    public Task<CharacterVisualSettings> Save(CharacterVisualSettings settings, CancellationToken ct) => characters.SaveVisualSettingsAsync(settings, ct);

    [HttpGet("defaults")]
    public CharacterVisualSettings Factory() => new();

    [HttpGet("/api/admin/users/{id:guid}/character")]
    public Task<CharacterDto> UserCharacter(Guid id, CancellationToken ct) => characters.AdminGetAsync(id, ct);

    /// <summary>Back to the default look (e.g. an offensive tattoo combination). Audited.</summary>
    [HttpPost("/api/admin/users/{id:guid}/character/reset")]
    public async Task<IActionResult> Reset(Guid id, CancellationToken ct)
    {
        await characters.AdminResetAsync(id, ct);
        return NoContent();
    }
}
