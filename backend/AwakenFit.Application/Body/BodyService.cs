using AwakenFit.Application.Common;
using AwakenFit.Application.Photos;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Body;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Body;

/// <summary>Encrypted bytes and what is needed to decrypt them (the key itself stays in configuration).</summary>
public sealed record EncryptedBlob(byte[] Cipher, byte[] Nonce, byte[] Tag, int KeyVersion);

/// <summary>F2 — AES-256-GCM for private files (progress photos), with its own keys and key versions.</summary>
public interface IBlobCipher
{
    EncryptedBlob Encrypt(byte[] plain, string context);
    byte[] Decrypt(EncryptedBlob blob, string context);
}

public sealed record MeasurementDto(DateOnly MeasuredOn, double? WeightKg, double? BodyFatPercent, double? NeckCm, double? ChestCm, double? WaistCm,
    double? HipsCm, double? ArmCm, double? ThighCm, double? CalfCm, string? Note, DateTimeOffset UpdatedAt)
{
    public static MeasurementDto From(BodyMeasurement m) => new(m.MeasuredOn, m.WeightKg, m.BodyFatPercent, m.NeckCm, m.ChestCm, m.WaistCm, m.HipsCm,
        m.ArmCm, m.ThighCm, m.CalfCm, m.Note, m.UpdatedAt);
}

public sealed record SaveMeasurementRequest(double? WeightKg, double? BodyFatPercent, double? NeckCm, double? ChestCm, double? WaistCm, double? HipsCm,
    double? ArmCm, double? ThighCm, double? CalfCm, string? Note);

/// <summary>First and latest values in the range, for the "then vs now" view.</summary>
public sealed record MeasurementsDto(IReadOnlyList<MeasurementDto> Items, MeasurementDto? First, MeasurementDto? Latest);

public sealed record ProgressPhotoDto(Guid Id, DateOnly TakenOn, PhotoPose Pose, string? Note, int Width, int Height, DateTimeOffset CreatedAt);

public sealed record UploadProgressPhoto(DateOnly? TakenOn, PhotoPose Pose, string? Note);

public interface IBodyService
{
    Task<MeasurementsDto> MeasurementsAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    /// <summary>One entry per day: saving the same day again replaces it.</summary>
    Task<MeasurementDto> SaveMeasurementAsync(DateOnly day, SaveMeasurementRequest request, CancellationToken ct = default);
    Task DeleteMeasurementAsync(DateOnly day, CancellationToken ct = default);
    Task<IReadOnlyList<ProgressPhotoDto>> PhotosAsync(CancellationToken ct = default);
    Task<ProgressPhotoDto> UploadPhotoAsync(Stream content, long length, UploadProgressPhoto meta, CancellationToken ct = default);
    /// <summary>The decrypted JPEG; owner only (no staff access).</summary>
    Task<byte[]> OpenPhotoAsync(Guid id, CancellationToken ct = default);
    Task DeletePhotoAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// F2 — body measurements and progress photos. Everything is private to the user: there is no friend, feed, leaderboard or
/// admin path to it. Photos lose EXIF/GPS (re-encoded) and are encrypted before they touch the disk.
/// </summary>
public sealed class BodyService(IAppDbContext db, ICurrentUser user, IClock clock, ISystemSettingsService settings, IImageProcessor images,
    IFileStorage storage, IBlobCipher cipher) : IBodyService
{
    public const int MaxRangeDays = 3660;

    public async Task<MeasurementsDto> MeasurementsAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var q = db.BodyMeasurements.AsNoTracking().Where(m => m.UserId == me);
        if (from is { } f) q = q.Where(m => m.MeasuredOn >= f);
        if (to is { } t) q = q.Where(m => m.MeasuredOn <= t);
        var list = (await q.OrderBy(m => m.MeasuredOn).Take(MaxRangeDays).ToListAsync(ct)).Select(MeasurementDto.From).ToList();
        return new MeasurementsDto(list, list.FirstOrDefault(), list.LastOrDefault());
    }

    public async Task<MeasurementDto> SaveMeasurementAsync(DateOnly day, SaveMeasurementRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var now = clock.UtcNow;
        if (day > DateOnly.FromDateTime(now.UtcDateTime).AddDays(1)) throw new DomainException("Measurements cannot be in the future", "MEASUREMENT_INVALID");
        var values = new MeasurementValues(r.WeightKg, r.BodyFatPercent, r.NeckCm, r.ChestCm, r.WaistCm, r.HipsCm, r.ArmCm, r.ThighCm, r.CalfCm);
        var m = await db.BodyMeasurements.FirstOrDefaultAsync(x => x.UserId == me && x.MeasuredOn == day, ct);
        if (m is null)
        {
            m = BodyMeasurement.Create(me, day, values, r.Note, now);
            db.BodyMeasurements.Add(m);
        }
        else m.Set(values, r.Note, now);
        await db.SaveChangesAsync(ct);
        return MeasurementDto.From(m);
    }

    public async Task DeleteMeasurementAsync(DateOnly day, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var m = await db.BodyMeasurements.FirstOrDefaultAsync(x => x.UserId == me && x.MeasuredOn == day, ct) ?? throw new NotFoundException("Measurement not found");
        db.BodyMeasurements.Remove(m);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ProgressPhotoDto>> PhotosAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        return (await db.ProgressPhotos.AsNoTracking().Where(p => p.UserId == me).OrderByDescending(p => p.TakenOn).ThenByDescending(p => p.CreatedAt)
            .ToListAsync(ct)).Select(ToDto).ToList();
    }

    public async Task<ProgressPhotoDto> UploadPhotoAsync(Stream content, long length, UploadProgressPhoto meta, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetAdvancedTrainingAsync(ct)).Body;
        var maxBytes = s.MaxPhotoMegabytes * 1024L * 1024L;
        if (length <= 0) throw new ValidationAppException("PHOTO_INVALID", "Empty file");
        if (length > maxBytes) throw new ValidationAppException("PHOTO_TOO_LARGE", $"Photo must be at most {s.MaxPhotoMegabytes} MB");
        var now = clock.UtcNow;
        var since = now.AddDays(-1);
        if (await db.ProgressPhotos.CountAsync(p => p.UserId == me && p.CreatedAt >= since, ct) >= s.MaxPhotosPerDay)
            throw new ValidationAppException("PHOTO_UPLOAD_LIMIT", "Too many progress photos today");
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var takenOn = meta.TakenOn ?? today;
        if (takenOn > today.AddDays(1)) throw new DomainException("The photo date cannot be in the future", "PHOTO_INVALID");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length > maxBytes) throw new ValidationAppException("PHOTO_TOO_LARGE", $"Photo must be at most {s.MaxPhotoMegabytes} MB");
        // Re-encoding drops EXIF (including GPS) before anything is stored.
        var processed = images.Process(buffer.ToArray(), s.PhotoMaxDimension, s.PhotoJpegQuality);
        var id = Guid.NewGuid();
        var blob = cipher.Encrypt(processed.Jpeg, Context(id));
        var path = $"private/{me:N}/{id:N}.bin";
        var photo = ProgressPhoto.Create(id, me, takenOn, meta.Pose, meta.Note, path, processed.Width, processed.Height, processed.Jpeg.LongLength,
            blob.Nonce, blob.Tag, blob.KeyVersion, now);
        await storage.SaveAsync(path, blob.Cipher, ct);
        db.ProgressPhotos.Add(photo);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(path, ct);
            throw;
        }
        return ToDto(photo);
    }

    public async Task<byte[]> OpenPhotoAsync(Guid id, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var p = await db.ProgressPhotos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.UserId == me, ct) ?? throw new NotFoundException("Photo not found");
        await using var stream = await storage.OpenReadAsync(p.Path, ct) ?? throw new NotFoundException("Photo not found");
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms, ct);
        return cipher.Decrypt(new EncryptedBlob(ms.ToArray(), p.Nonce, p.Tag, p.KeyVersion), Context(p.Id));
    }

    public async Task DeletePhotoAsync(Guid id, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var p = await db.ProgressPhotos.FirstOrDefaultAsync(x => x.Id == id && x.UserId == me, ct) ?? throw new NotFoundException("Photo not found");
        db.ProgressPhotos.Remove(p);
        await db.SaveChangesAsync(ct);
        await storage.DeleteAsync(p.Path, ct);
    }

    /// <summary>Binds the ciphertext to its photo, so a file cannot be swapped for another one.</summary>
    private static string Context(Guid id) => $"progress-photo:{id:N}";

    private static ProgressPhotoDto ToDto(ProgressPhoto p) => new(p.Id, p.TakenOn, p.Pose, p.Note, p.Width, p.Height, p.CreatedAt);
}
