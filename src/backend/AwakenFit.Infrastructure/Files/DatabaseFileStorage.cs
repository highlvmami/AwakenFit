using AwakenFit.Application.Photos;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Infrastructure.Files;

/// <summary>An uploaded file kept inside PostgreSQL, so it survives redeploys on hosts without a persistent disk.</summary>
public sealed class StoredFile
{
    public string Path { get; set; } = "";
    public byte[] Content { get; set; } = [];
    public long SizeBytes { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> b)
    {
        b.ToTable("StoredFiles");
        b.HasKey(f => f.Path);
        b.Property(f => f.Path).HasMaxLength(300);
        b.Property(f => f.Content).IsRequired();
    }
}

/// <summary>
/// Storage:Provider = "database". Photos are re-encoded JPEGs of a few hundred KB, so a table is enough for a
/// small community and the files move together with the database (backups, host changes).
/// </summary>
public sealed class DatabaseFileStorage(IServiceScopeFactory scopes) : IFileStorage
{
    public async Task SaveAsync(string path, byte[] content, CancellationToken ct = default)
    {
        Validate(path);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var file = await db.StoredFiles.FindAsync([path], ct);
        if (file is null) db.StoredFiles.Add(file = new StoredFile { Path = path });
        file.Content = content;
        file.SizeBytes = content.LongLength;
        file.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<Stream?> OpenReadAsync(string path, CancellationToken ct = default)
    {
        Validate(path);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var bytes = await db.StoredFiles.AsNoTracking().Where(f => f.Path == path).Select(f => f.Content).FirstOrDefaultAsync(ct);
        return bytes is null ? null : new MemoryStream(bytes, writable: false);
    }

    public async Task DeleteAsync(string path, CancellationToken ct = default)
    {
        Validate(path);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var file = await db.StoredFiles.FindAsync([path], ct);
        if (file is null) return;
        db.StoredFiles.Remove(file);
        await db.SaveChangesAsync(ct);
    }

    private static void Validate(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 300 || path.Contains("..") || System.IO.Path.IsPathRooted(path))
            throw new InvalidOperationException("Invalid storage path");
    }
}
