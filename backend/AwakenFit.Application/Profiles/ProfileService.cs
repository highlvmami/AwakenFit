using AwakenFit.Application.Common;
using AwakenFit.Application.Photos;
using AwakenFit.Application.Progression;
using AwakenFit.Domain;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Profiles;

public sealed record ProfileHighlightsDto(int TotalWorkouts, int TotalMinutes, int CurrentStreak, int LongestStreak, int ActiveDays);

public sealed record ProfileDto(Guid UserId, string UserName, DateTimeOffset JoinedAt, string? Bio, IReadOnlyList<Guid> FavoriteSportIds,
    ProfileVisibility Visibility, bool HasAvatar, ProfileHighlightsDto Highlights);

public sealed record UpdateProfileRequest(string? Bio, List<Guid>? FavoriteSportIds, ProfileVisibility Visibility);

public sealed record AvatarFile(Stream Content, string ContentType);

public interface IProfileService
{
    Task<ProfileDto> GetMineAsync(CancellationToken ct = default);
    /// <summary>Any user's profile, without access checks (the social service decides who may see it).</summary>
    Task<ProfileDto> GetForUserAsync(Guid userId, CancellationToken ct = default);
    Task<ProfileDto> UpdateAsync(UpdateProfileRequest request, CancellationToken ct = default);
    Task<ProfileDto> SetAvatarAsync(Stream content, long length, CancellationToken ct = default);
    Task<ProfileDto> RemoveAvatarAsync(CancellationToken ct = default);
    Task<AvatarFile?> OpenAvatarAsync(Guid userId, CancellationToken ct = default);
}

/// <summary>Profile tab data (spec §9): bio, favorite sports, avatar, visibility and highlights.</summary>
public sealed class ProfileService(IAppDbContext db, ICurrentUser user, IClock clock, IUserDirectory users,
    IImageProcessor images, IFileStorage files, Social.IProfanityService profanity) : IProfileService
{
    public const int AvatarSize = 256;
    public const long MaxAvatarBytes = 8 * 1024 * 1024;

    public async Task<ProfileDto> GetMineAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var profile = await db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == uid, ct) ?? UserProfile.Create(uid, clock.UtcNow);
        return await ToDtoAsync(profile, ct);
    }

    public async Task<ProfileDto> GetForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var profile = await db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct) ?? UserProfile.Create(userId, clock.UtcNow);
        return await ToDtoAsync(profile, ct);
    }

    public async Task<ProfileDto> UpdateAsync(UpdateProfileRequest r, CancellationToken ct = default)
    {
        var profile = await TrackedAsync(ct);
        var favs = (r.FavoriteSportIds ?? new()).Distinct().ToList();
        var known = await db.Sports.Where(s => favs.Contains(s.Id)).Select(s => s.Id).ToListAsync(ct);
        if (known.Count != favs.Count) throw new ValidationAppException("SPORT_NOT_FOUND", "Unknown sport");
        profile.Update(r.Bio, favs, r.Visibility, clock.UtcNow);
        // O7 — bios are masked, not rejected.
        if (profile.Bio is { } bio) profile.SetBio((await profanity.GetAsync(ct)).Mask(bio), clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(profile, ct);
    }

    public async Task<ProfileDto> SetAvatarAsync(Stream content, long length, CancellationToken ct = default)
    {
        if (length <= 0 || length > MaxAvatarBytes) throw new DomainException("Image is too large", "PHOTO_TOO_LARGE");
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        var processed = images.Process(ms.ToArray(), AvatarSize, 85);
        var profile = await TrackedAsync(ct);
        var old = profile.AvatarPath;
        var path = $"avatars/{profile.UserId:N}/{Guid.NewGuid():N}.jpg";
        await files.SaveAsync(path, processed.Jpeg, ct);
        profile.SetAvatar(path, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        if (old is not null) await files.DeleteAsync(old, ct);
        return await ToDtoAsync(profile, ct);
    }

    public async Task<ProfileDto> RemoveAvatarAsync(CancellationToken ct = default)
    {
        var profile = await TrackedAsync(ct);
        var old = profile.AvatarPath;
        profile.SetAvatar(null, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        if (old is not null) await files.DeleteAsync(old, ct);
        return await ToDtoAsync(profile, ct);
    }

    public async Task<AvatarFile?> OpenAvatarAsync(Guid userId, CancellationToken ct = default)
    {
        var path = await db.UserProfiles.AsNoTracking().Where(p => p.UserId == userId).Select(p => p.AvatarPath).FirstOrDefaultAsync(ct);
        if (path is null) return null;
        var stream = await files.OpenReadAsync(path, ct);
        return stream is null ? null : new AvatarFile(stream, "image/jpeg");
    }

    private async Task<UserProfile> TrackedAsync(CancellationToken ct)
    {
        var uid = user.RequireUserId();
        var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == uid, ct);
        if (profile is not null) return profile;
        profile = UserProfile.Create(uid, clock.UtcNow);
        db.UserProfiles.Add(profile);
        return profile;
    }

    private async Task<ProfileDto> ToDtoAsync(UserProfile p, CancellationToken ct)
    {
        var summary = await users.GetAsync(p.UserId, ct) ?? throw new NotFoundException("User not found");
        var tz = await db.UserSettings.AsNoTracking().Where(s => s.UserId == p.UserId).Select(s => s.TimeZoneId).FirstOrDefaultAsync(ct);
        var workouts = await db.Workouts.AsNoTracking()
            .Where(w => w.UserId == p.UserId && w.DeletedAt == null && w.ReviewStatus == ReviewStatus.Approved)
            .Select(w => new { w.StartedAt, w.DurationSeconds, w.TimeZoneId }).ToListAsync(ct);
        var days = workouts.Select(w => ProgressionService.LocalDate(w.StartedAt, w.TimeZoneId ?? tz)).ToList();
        var (current, longest) = Streaks(days, ProgressionService.LocalDate(clock.UtcNow, tz));
        return new ProfileDto(p.UserId, summary.UserName, summary.CreatedAt, p.Bio, p.FavoriteSportIds, p.Visibility, p.AvatarPath is not null,
            new ProfileHighlightsDto(workouts.Count, workouts.Sum(w => w.DurationSeconds) / 60, current, longest, days.Distinct().Count()));
    }

    /// <summary>Consecutive training days. The current streak survives until the end of today.</summary>
    public static (int Current, int Longest) Streaks(IEnumerable<DateOnly> trainingDays, DateOnly today)
    {
        var set = trainingDays.Distinct().OrderBy(d => d).ToList();
        int longest = 0, run = 0;
        DateOnly? prev = null;
        foreach (var d in set)
        {
            run = prev is { } p && d.DayNumber - p.DayNumber == 1 ? run + 1 : 1;
            longest = Math.Max(longest, run);
            prev = d;
        }
        var lookup = set.ToHashSet();
        var cursor = lookup.Contains(today) ? today : today.AddDays(-1);
        var current = 0;
        while (lookup.Contains(cursor)) { current++; cursor = cursor.AddDays(-1); }
        return (current, longest);
    }
}
