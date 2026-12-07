using AwakenFit.Application.Common;
using AwakenFit.Application.Photos;
using AwakenFit.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace AwakenFit.Infrastructure.Files;

public sealed class StorageOptions
{
    public const string Section = "Storage";
    /// <summary>Root folder for uploaded files. Outside wwwroot: files are only served through authorized endpoints.</summary>
    public string Root { get; set; } = "data";
}

public sealed class LocalFileStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(options.Value.Root);

    public async Task SaveAsync(string path, byte[] content, CancellationToken ct = default)
    {
        var full = Resolve(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, content, ct);
    }

    public Task<Stream?> OpenReadAsync(string path, CancellationToken ct = default)
    {
        var full = Resolve(path);
        return Task.FromResult<Stream?>(File.Exists(full) ? File.OpenRead(full) : null);
    }

    public Task DeleteAsync(string path, CancellationToken ct = default)
    {
        var full = Resolve(path);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    private string Resolve(string path)
    {
        var full = Path.GetFullPath(Path.Combine(_root, path));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Path escapes storage root");
        return full;
    }
}

/// <summary>
/// Re-encodes uploads with ImageSharp: honours EXIF orientation, then drops every metadata profile
/// (EXIF incl. GPS, IPTC, XMP, ICC) so nothing about the device or location is kept.
/// </summary>
public sealed class ImageSharpProcessor : IImageProcessor
{
    public ProcessedImage Process(byte[] input, int maxDimension, int jpegQuality)
    {
        Image<Rgb24> image;
        try
        {
            image = Image.Load<Rgb24>(input);
        }
        catch (Exception e) when (e is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            throw new ValidationAppException("PHOTO_INVALID", "The file is not a supported image");
        }

        using (image)
        {
            if (image.Width < 64 || image.Height < 64) throw new ValidationAppException("PHOTO_INVALID", "Image is too small");
            image.Mutate(x => x.AutoOrient());
            if (image.Width > maxDimension || image.Height > maxDimension)
                image.Mutate(x => x.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(maxDimension, maxDimension) }));
            image.Metadata.ExifProfile = null;
            image.Metadata.IptcProfile = null;
            image.Metadata.XmpProfile = null;
            image.Metadata.IccProfile = null;

            using var output = new MemoryStream();
            image.SaveAsJpeg(output, new JpegEncoder { Quality = jpegQuality, SkipMetadata = true });

            using var thumb = image.CloneAs<L8>();
            thumb.Mutate(x => x.Resize(8, 8));
            var gray = new byte[64];
            thumb.CopyPixelDataTo(gray);
            return new ProcessedImage(output.ToArray(), image.Width, image.Height, gray);
        }
    }
}

public sealed class UserDirectory(UserManager<ApplicationUser> users, AwakenFit.Infrastructure.Persistence.AppDbContext db) : IUserDirectory
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var list = ids.Distinct().ToList();
        return await users.Users.AsNoTracking().Where(u => list.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UserName ?? "?", ct);
    }

    public async Task<UserSummary?> GetAsync(Guid id, CancellationToken ct = default) =>
        await users.Users.AsNoTracking().Where(u => u.Id == id)
            .Select(u => new UserSummary(u.Id, u.UserName ?? "?", u.CreatedAt, u.PreferredLanguage)).FirstOrDefaultAsync(ct);

    public async Task<UserSummary?> FindByUserNameAsync(string userName, CancellationToken ct = default)
    {
        var normalized = users.NormalizeName(userName?.Trim() ?? "");
        return await users.Users.AsNoTracking().Where(u => u.NormalizedUserName == normalized)
            .Select(u => new UserSummary(u.Id, u.UserName ?? "?", u.CreatedAt, u.PreferredLanguage)).FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<UserSummary>> SearchAsync(string prefix, int take, CancellationToken ct = default)
    {
        var p = users.NormalizeName(prefix.Trim());
        var now = DateTimeOffset.UtcNow;
        return await users.Users.AsNoTracking()
            .Where(u => u.NormalizedUserName != null && u.NormalizedUserName.StartsWith(p) && (u.LockoutEnd == null || u.LockoutEnd < now))
            .OrderBy(u => u.NormalizedUserName!.Length).ThenBy(u => u.NormalizedUserName).Take(take)
            .Select(u => new UserSummary(u.Id, u.UserName ?? "?", u.CreatedAt, u.PreferredLanguage)).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, UserSummary>> GetManyAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var list = ids.Distinct().ToList();
        return await users.Users.AsNoTracking().Where(u => list.Contains(u.Id))
            .Select(u => new UserSummary(u.Id, u.UserName ?? "?", u.CreatedAt, u.PreferredLanguage)).ToDictionaryAsync(u => u.Id, ct);
    }

    public async Task<IReadOnlyList<UserSummary>> ListActiveAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await users.Users.AsNoTracking().Where(u => u.LockoutEnd == null || u.LockoutEnd < now)
            .Select(u => new UserSummary(u.Id, u.UserName ?? "?", u.CreatedAt, u.PreferredLanguage)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UserSummary>> NextForJobAsync(Guid jobId, DateTimeOffset createdBefore, IReadOnlyCollection<Guid>? only, int take,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var q = db.Users.AsNoTracking().Where(u => u.CreatedAt <= createdBefore && (u.LockoutEnd == null || u.LockoutEnd < now)
                                                   && !db.AdminJobReceipts.Any(r => r.JobId == jobId && r.UserId == u.Id));
        if (only is { Count: > 0 })
        {
            var ids = only.ToList();
            q = q.Where(u => ids.Contains(u.Id));
        }
        return await q.OrderBy(u => u.CreatedAt).ThenBy(u => u.UserName).Take(take)
            .Select(u => new UserSummary(u.Id, u.UserName ?? "?", u.CreatedAt, u.PreferredLanguage)).ToListAsync(ct);
    }

    public Task<int> CountActiveAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return users.Users.CountAsync(u => u.LockoutEnd == null || u.LockoutEnd < now, ct);
    }
}
