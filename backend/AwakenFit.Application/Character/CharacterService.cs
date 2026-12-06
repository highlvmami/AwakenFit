using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Economy;
using AwakenFit.Application.Motivation;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Character;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Character;

public sealed record PartDto(string Key, string Slot, LocalizedText Name, string Shape, IReadOnlyDictionary<string, double> Params,
    string? Color, string? Color2, bool IsDefault, bool Unlocked, UnlockRule? Unlock, int SortOrder, bool ItemOnly = false);

/// <param name="Gear">Stage 7 — slots whose look comes from worn gear or cosmetics (C1, C4).</param>
/// <param name="Companion">C5 — the pet beside the character.</param>
public sealed record CharacterDto(CharacterAppearance Appearance, IReadOnlyList<SavedLook> Looks, int LookSlots,
    CharacterVisualState Visual, IReadOnlyList<PartDto> Parts, IReadOnlyDictionary<string, LookOverride>? Gear = null,
    CompanionLook? Companion = null);

/// <summary>C6 — what others see in the character showcase.</summary>
public sealed record ShowcaseDto(Guid UserId, string UserName, int Level, CharacterAppearance Appearance, CharacterVisualState Visual,
    IReadOnlyList<PartDto> Parts, IReadOnlyDictionary<string, LookOverride>? Gear = null, CompanionLook? Companion = null);

public sealed record SaveLookRequest(string Name);

public interface ICharacterService
{
    Task<CharacterDto> GetMineAsync(CancellationToken ct = default);
    Task<CharacterDto> SaveAsync(CharacterAppearance appearance, CancellationToken ct = default);
    Task<CharacterDto> SaveLookAsync(int slot, SaveLookRequest request, CancellationToken ct = default);
    Task<CharacterDto> ApplyLookAsync(int slot, CancellationToken ct = default);
    Task<CharacterDto> DeleteLookAsync(int slot, CancellationToken ct = default);
    Task<ShowcaseDto> GetShowcaseAsync(string userName, CancellationToken ct = default);
    Task<CharacterDto> AdminGetAsync(Guid userId, CancellationToken ct = default);
    Task AdminResetAsync(Guid userId, CancellationToken ct = default);
    Task<CharacterVisualSettings> GetVisualSettingsAsync(CancellationToken ct = default);
    Task<CharacterVisualSettings> SaveVisualSettingsAsync(CharacterVisualSettings settings, CancellationToken ct = default);
}

/// <summary>Stage 6 — the 3D character (spec §8, H2, K1, K2, K5, K7, C6). Unlocks and visuals are decided here, not in the client.</summary>
public sealed class CharacterService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IContentService content,
    IProgressionService progression,
    IUserDirectory users,
    IAuditService audit,
    IGearService gear) : ICharacterService
{
    public Task<CharacterDto> GetMineAsync(CancellationToken ct = default) => BuildAsync(user.RequireUserId(), ct);

    public async Task<CharacterDto> SaveAsync(CharacterAppearance appearance, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var (character, catalog, unlock) = await LoadForEditAsync(uid, ct);
        CheckParts(appearance, catalog, unlock, character.Appearance);
        character.SetAppearance(appearance, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    public async Task<CharacterDto> SaveLookAsync(int slot, SaveLookRequest request, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var s = await settings.GetCharacterVisualsAsync(ct);
        var (character, _, _) = await LoadForEditAsync(uid, ct);
        character.SaveLook(slot, request.Name, s.LookSlots, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    public async Task<CharacterDto> ApplyLookAsync(int slot, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var (character, catalog, unlock) = await LoadForEditAsync(uid, ct);
        var look = character.Looks.FirstOrDefault(l => l.Slot == slot) ?? throw new DomainException("This look slot is empty", "LOOK_SLOT");
        // A look saved earlier may use a part an admin has since removed or locked: apply what is still valid.
        character.SetAppearance(Sanitize(look.Appearance, catalog, unlock), clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    public async Task<CharacterDto> DeleteLookAsync(int slot, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var (character, _, _) = await LoadForEditAsync(uid, ct);
        character.DeleteLook(slot, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await BuildAsync(uid, ct);
    }

    public async Task<ShowcaseDto> GetShowcaseAsync(string userName, CancellationToken ct = default)
    {
        var target = await users.FindByUserNameAsync(userName, ct) ?? throw new NotFoundException("User not found");
        var viewer = user.UserId;
        var visibility = await db.UserProfiles.AsNoTracking().Where(p => p.UserId == target.Id).Select(p => (ProfileVisibility?)p.Visibility)
            .FirstOrDefaultAsync(ct) ?? ProfileVisibility.Friends;
        var allowed = viewer == target.Id || user.IsInRole(Roles.Admin) || visibility == ProfileVisibility.Public;
        // Friends arrive in stage 9; until then "friends only" profiles are visible to their owner and admins.
        if (!allowed) throw new ForbiddenAppException("PROFILE_PRIVATE", "This profile is not public");
        var dto = await BuildAsync(target.Id, ct);
        var level = (await progression.GetForUserAsync(target.Id, ct)).Level;
        var used = dto.Appearance.UsedParts().Select(p => p.Key).ToHashSet();
        var gearParts = dto.Gear?.Values.Select(g => g.Part).ToHashSet() ?? [];
        return new ShowcaseDto(target.Id, target.UserName, level, dto.Appearance, dto.Visual,
            dto.Parts.Where(p => used.Contains(p.Key) || gearParts.Contains(p.Key)).ToList(), dto.Gear, dto.Companion);
    }

    public Task<CharacterDto> AdminGetAsync(Guid userId, CancellationToken ct = default) => BuildAsync(userId, ct);

    public async Task AdminResetAsync(Guid userId, CancellationToken ct = default)
    {
        var row = await db.UserCharacters.FirstOrDefaultAsync(c => c.UserId == userId, ct);
        if (row is null) return;
        audit.Record(AuditActions.CharacterReset, nameof(UserCharacter), userId.ToString(), row.Appearance, null);
        db.UserCharacters.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    public Task<CharacterVisualSettings> GetVisualSettingsAsync(CancellationToken ct = default) => settings.GetCharacterVisualsAsync(ct);

    public Task<CharacterVisualSettings> SaveVisualSettingsAsync(CharacterVisualSettings s, CancellationToken ct = default) =>
        settings.UpdateCharacterVisualsAsync(s, ct);

    // ------------------------------------------------------------------------------------------------ internals

    private async Task<(UserCharacter Character, IReadOnlyList<Content<PartSpec>> Catalog, UnlockContext Unlock)> LoadForEditAsync(Guid uid, CancellationToken ct)
    {
        var catalog = await content.ActiveAsync<PartSpec>(ContentTypes.Part, ct);
        var unlock = await UnlockContextAsync(uid, await settings.GetCharacterVisualsAsync(ct), ct);
        var character = await db.UserCharacters.FirstOrDefaultAsync(c => c.UserId == uid, ct);
        if (character is null)
        {
            character = UserCharacter.Create(uid, DefaultAppearance(catalog), clock.UtcNow);
            db.UserCharacters.Add(character);
        }
        return (character, catalog, unlock);
    }

    /// <summary>Every part must exist, sit in the right slot and be unlocked. Parts already worn stay allowed (grandfathered).</summary>
    private static void CheckParts(CharacterAppearance appearance, IReadOnlyList<Content<PartSpec>> catalog, UnlockContext unlock, CharacterAppearance current)
    {
        appearance.Validate();
        var byKey = catalog.ToDictionary(c => c.Key);
        var worn = current.UsedParts().Select(p => p.Key).ToHashSet();
        foreach (var (slot, key) in appearance.UsedParts())
        {
            if (!byKey.TryGetValue(key, out var part) || part.Spec.Slot != slot)
                throw new DomainException($"Unknown {slot} part '{key}'", "PART_UNKNOWN");
            if (part.Spec.ItemOnly) throw new DomainException($"Part '{key}' comes from an item", "PART_LOCKED");
            if (!worn.Contains(key) && !Unlocks.IsUnlocked(part.Spec.Unlock, unlock))
                throw new DomainException($"Part '{key}' is locked", "PART_LOCKED");
        }
        foreach (var slot in PartSlots.Single.Where(s => !PartSlots.Optional.Contains(s)))
        {
            if (!appearance.Parts.ContainsKey(slot) && catalog.Any(c => c.Spec.Slot == slot))
                throw new DomainException($"Slot '{slot}' needs a part", "CHARACTER_INVALID");
        }
    }

    /// <summary>Drops parts that no longer exist or are locked and fills required slots with defaults.</summary>
    internal static CharacterAppearance Sanitize(CharacterAppearance a, IReadOnlyList<Content<PartSpec>> catalog, UnlockContext unlock)
    {
        bool Ok(string slot, string key) => catalog.Any(c => c.Key == key && c.Spec.Slot == slot && !c.Spec.ItemOnly && Unlocks.IsUnlocked(c.Spec.Unlock, unlock));
        var parts = a.Parts.Where(p => Ok(p.Key, p.Value)).ToDictionary(p => p.Key, p => p.Value);
        foreach (var (slot, key) in DefaultAppearance(catalog).Parts)
        {
            if (!parts.ContainsKey(slot) && !PartSlots.Optional.Contains(slot)) parts[slot] = key;
        }
        return a with
        {
            Parts = parts,
            Marks = a.Marks.Where(k => Ok(PartSlots.Mark, k)).ToList(),
            Accessories = a.Accessories.Where(k => Ok(PartSlots.Accessory, k)).ToList(),
        };
    }

    /// <summary>A new character wears the parts marked as default (first by sort order when none is marked).</summary>
    internal static CharacterAppearance DefaultAppearance(IReadOnlyList<Content<PartSpec>> catalog)
    {
        var parts = new Dictionary<string, string>();
        foreach (var slot in PartSlots.Single)
        {
            var inSlot = catalog.Where(c => c.Spec.Slot == slot && !c.Spec.ItemOnly && (c.Spec.Unlock is null || c.Spec.Unlock.Kind == UnlockKind.None))
                .OrderByDescending(c => c.Spec.IsDefault).ThenBy(c => c.SortOrder).ToList();
            if (inSlot.Count == 0) continue;
            if (PartSlots.Optional.Contains(slot) && !inSlot[0].Spec.IsDefault) continue;
            parts[slot] = inSlot[0].Key;
        }
        return new CharacterAppearance { Parts = parts };
    }

    private async Task<UnlockContext> UnlockContextAsync(Guid uid, CharacterVisualSettings s, CancellationToken ct)
    {
        var level = (await progression.GetForUserAsync(uid, ct)).Level;
        var achievementIds = await db.RewardGrants.AsNoTracking().Where(g => g.UserId == uid && g.Kind == GrantKinds.Achievement && g.SourceId != null)
            .Select(g => g.SourceId!.Value).Distinct().ToListAsync(ct);
        var achievementKeys = (await content.ActiveAsync<AchievementSpec>(ContentTypes.Achievement, ct))
            .Where(a => achievementIds.Contains(a.Id)).Select(a => a.Key).ToHashSet();
        // Prestige (J5) and events (F1) arrive in stage 12.
        return new UnlockContext(level, await RankAsync(uid, ct), achievementKeys, 0, new HashSet<string>());
    }

    private async Task<CharacterDto> BuildAsync(Guid uid, CancellationToken ct)
    {
        var s = await settings.GetCharacterVisualsAsync(ct);
        var catalog = await content.ActiveAsync<PartSpec>(ContentTypes.Part, ct);
        var unlock = await UnlockContextAsync(uid, s, ct);
        var row = await db.UserCharacters.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == uid, ct);
        var appearance = row?.Appearance ?? DefaultAppearance(catalog);
        var parts = catalog.OrderBy(c => c.SortOrder).Select(c => new PartDto(c.Key, c.Spec.Slot, c.Spec.Name, c.Spec.Shape, c.Spec.Params,
            c.Spec.Color, c.Spec.Color2, c.Spec.IsDefault, Unlocks.IsUnlocked(c.Spec.Unlock, unlock), c.Spec.Unlock, c.SortOrder, c.Spec.ItemOnly)).ToList();
        var looks = (row?.Looks ?? new()).Where(l => l.Slot <= s.LookSlots).ToList();
        var p = await progression.GetForUserAsync(uid, ct);
        var state = await gear.ReadAsync(uid, p.TotalXp, ct);
        return new CharacterDto(appearance, looks, s.LookSlots, await VisualAsync(uid, s, ct), parts, state.Looks, state.Companion);
    }

    private async Task<CharacterVisualState> VisualAsync(Guid uid, CharacterVisualSettings s, CancellationToken ct)
    {
        var p = await progression.GetForUserAsync(uid, ct);
        var b = await settings.GetGameBalanceAsync(ct);
        var now = clock.UtcNow;
        var since = now.AddDays(-Math.Max(7, b.Fatigue.LookbackDays));
        var rewards = await db.WorkoutRewards.AsNoTracking()
            .Where(r => r.UserId == uid && r.StartedAt >= since && r.HeldReason != ProgressionService.HeldRejected).ToListAsync(ct);
        var fatigue = FatigueModel.At(now, rewards.Select(r => new FatigueModel.LoadEvent(r.StartedAt, r.MuscleLoads)), b.Fatigue);
        var lastWorkout = await db.Workouts.AsNoTracking().Where(w => w.UserId == uid && w.DeletedAt == null)
            .OrderByDescending(w => w.StartedAt).Select(w => new { w.StartedAt, w.DurationSeconds }).FirstOrDefaultAsync(ct);
        var lastRecord = rewards.Where(r => r.Records.Count > 0).Select(r => (DateTimeOffset?)r.StartedAt).Max();
        var input = new VisualInput(p.Stats.ToDictionary(x => x.Code, x => x.Total), p.Level, fatigue.Count == 0 ? 0 : fatigue.Values.Max(),
            lastWorkout is null ? null : lastWorkout.StartedAt.AddSeconds(lastWorkout.DurationSeconds), lastRecord, now, await RankAsync(uid, ct));
        return CharacterVisuals.Compute(input, s);
    }

    /// <summary>A5 — the rank earned through promotion exams (E until the first exam).</summary>
    private async Task<string> RankAsync(Guid uid, CancellationToken ct) =>
        await db.UserCombats.AsNoTracking().Where(c => c.UserId == uid).Select(c => c.Rank).FirstOrDefaultAsync(ct) ?? "E";
}
