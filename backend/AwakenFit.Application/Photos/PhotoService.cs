using System.Security.Cryptography;
using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Photos;
using AwakenFit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Photos;

/// <summary>Result of re-encoding an upload: a clean JPEG (no EXIF/GPS) and an 8×8 grayscale thumbnail for hashing.</summary>
public sealed record ProcessedImage(byte[] Jpeg, int Width, int Height, byte[] Gray8x8);

public interface IImageProcessor
{
    /// <summary>Decodes, auto-orients, strips metadata, downsizes to <paramref name="maxDimension"/> and re-encodes as JPEG.</summary>
    ProcessedImage Process(byte[] input, int maxDimension, int jpegQuality);
}

public interface IFileStorage
{
    Task SaveAsync(string path, byte[] content, CancellationToken ct = default);
    Task<Stream?> OpenReadAsync(string path, CancellationToken ct = default);
    Task DeleteAsync(string path, CancellationToken ct = default);
}

public sealed record PhotoDto(Guid Id, int Width, int Height, long SizeBytes, bool LooksLikeEarlierPhoto);

public interface IPhotoService
{
    Task<PhotoDto> UploadAsync(Stream content, long length, CancellationToken ct = default);
    /// <summary>Owner or staff only.</summary>
    Task<Stream> OpenAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// Proof photos for photo-required sports. Exact duplicates (same SHA-256) are refused; near-duplicates by
/// average hash are accepted but the workout goes to the admin review queue.
/// </summary>
public sealed class PhotoService(AwakenFit.Application.Social.IFriendGraph graph, IAppDbContext db, ICurrentUser user, IClock clock, IImageProcessor images,
    IFileStorage storage, ISystemSettingsService settings) : IPhotoService
{
    public const int SimilarityLookbackDays = 180;
    public const int UploadsPerDayFactor = 3;

    public async Task<PhotoDto> UploadAsync(Stream content, long length, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var rules = await settings.GetWorkoutRulesAsync(ct);
        var maxBytes = rules.MaxPhotoMegabytes * 1024L * 1024L;
        if (length <= 0) throw new ValidationAppException("PHOTO_INVALID", "Empty file");
        if (length > maxBytes) throw new ValidationAppException("PHOTO_TOO_LARGE", $"Photo must be at most {rules.MaxPhotoMegabytes} MB");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length > maxBytes) throw new ValidationAppException("PHOTO_TOO_LARGE", $"Photo must be at most {rules.MaxPhotoMegabytes} MB");
        var original = buffer.ToArray();
        var sha = Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant();

        var existing = await db.WorkoutPhotos.FirstOrDefaultAsync(p => p.Sha256 == sha, ct);
        if (existing is not null)
        {
            // A retried upload (offline sync) of a photo not yet used returns the same record.
            if (existing.UserId == uid && existing.WorkoutId is null)
                return new PhotoDto(existing.Id, existing.Width, existing.Height, existing.SizeBytes, existing.SimilarToPhotoId is not null);
            throw new ConflictException("PHOTO_DUPLICATE", "This photo was already used");
        }

        var now = clock.UtcNow;
        var since = now.AddDays(-1);
        if (await db.WorkoutPhotos.CountAsync(p => p.UserId == uid && p.CreatedAt >= since, ct) >= rules.MaxPhotoWorkoutsPerDay * UploadsPerDayFactor)
            throw new ValidationAppException("PHOTO_UPLOAD_LIMIT", "Too many photo uploads today");

        var processed = images.Process(original, rules.PhotoMaxDimension, rules.PhotoJpegQuality);
        var hash = PerceptualHash.Average(processed.Gray8x8);

        var lookback = now.AddDays(-SimilarityLookbackDays);
        var candidates = await db.WorkoutPhotos.AsNoTracking().Where(p => p.CreatedAt >= lookback)
            .Select(p => new { p.Id, p.AverageHash }).ToListAsync(ct);
        var similar = candidates
            .Select(c => new { c.Id, Distance = PerceptualHash.Distance(c.AverageHash, hash) })
            .Where(c => c.Distance <= rules.SimilarPhotoMaxDistance)
            .OrderBy(c => c.Distance).FirstOrDefault();

        var id = Guid.NewGuid();
        var path = $"photos/{now:yyyy}/{now:MM}/{id:N}.jpg";
        await storage.SaveAsync(path, processed.Jpeg, ct);
        var photo = WorkoutPhoto.Create(uid, path, sha, hash, processed.Width, processed.Height, processed.Jpeg.LongLength, similar?.Id, now);
        db.WorkoutPhotos.Add(photo);
        await db.SaveChangesAsync(ct);
        return new PhotoDto(photo.Id, photo.Width, photo.Height, photo.SizeBytes, similar is not null);
    }

    public async Task<Stream> OpenAsync(Guid id, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var photo = await db.WorkoutPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Photo not found");
        var staff = user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Moderator);
        if (photo.UserId != uid && !staff && !await SharedWithAsync(photo, uid, ct)) throw new NotFoundException("Photo not found");
        return await storage.OpenReadAsync(photo.StoragePath, ct) ?? throw new NotFoundException("Photo file missing");
    }

    /// <summary>D6 — a friend may see a photo the owner chose to share in the activity feed.</summary>
    private async Task<bool> SharedWithAsync(AwakenFit.Domain.Photos.WorkoutPhoto photo, Guid viewer, CancellationToken ct)
    {
        if (photo.WorkoutId is not { } wid) return false;
        // Halı saha — friends tagged on the match see its photo (spec §5), unless they declined.
        if (await db.WorkoutTags.AnyAsync(t => t.WorkoutId == wid && t.TaggedUserId == viewer
                && t.Status != AwakenFit.Domain.Competition.TagStatus.Declined, ct))
            return true;
        var shared = await db.FeedEvents.AnyAsync(e => e.WorkoutId == wid && e.UserId == photo.UserId && e.PhotoShared, ct);
        if (!shared) return false;
        var sharing = await db.UserProfiles.AsNoTracking().Where(p => p.UserId == photo.UserId).Select(p => p.Sharing).FirstOrDefaultAsync(ct);
        return (sharing?.Photos ?? false) && await graph.AreFriendsAsync(photo.UserId, viewer, ct);
    }
}
