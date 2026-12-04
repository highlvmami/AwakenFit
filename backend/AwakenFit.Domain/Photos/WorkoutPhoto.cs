namespace AwakenFit.Domain.Photos;

/// <summary>
/// A proof photo (halı saha). Stored re-encoded without EXIF. Sha256 blocks exact duplicates;
/// AverageHash finds near-duplicates (re-saved / cropped copies) that go to the review queue.
/// </summary>
public class WorkoutPhoto
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string StoragePath { get; private set; } = string.Empty;
    public string Sha256 { get; private set; } = string.Empty;
    public ulong AverageHash { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public long SizeBytes { get; private set; }
    public Guid? WorkoutId { get; private set; }
    /// <summary>Id of an older photo this one looks like, if any.</summary>
    public Guid? SimilarToPhotoId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private WorkoutPhoto() { }

    public static WorkoutPhoto Create(Guid userId, string storagePath, string sha256, ulong averageHash,
        int width, int height, long sizeBytes, Guid? similarTo, DateTimeOffset now) => new()
    {
        UserId = userId, StoragePath = storagePath, Sha256 = sha256, AverageHash = averageHash,
        Width = width, Height = height, SizeBytes = sizeBytes, SimilarToPhotoId = similarTo, CreatedAt = now,
    };

    public void AttachTo(Guid workoutId)
    {
        if (WorkoutId is not null && WorkoutId != workoutId) throw new DomainException("This photo is already used by another workout", "PHOTO_ALREADY_USED");
        WorkoutId = workoutId;
    }
}

public static class PerceptualHash
{
    /// <summary>
    /// Average hash of an 8×8 grayscale thumbnail (64 luminance values 0-255): bit i is 1 when pixel i is
    /// brighter than the mean. Robust to re-compression and resizing.
    /// </summary>
    public static ulong Average(ReadOnlySpan<byte> gray64)
    {
        if (gray64.Length != 64) throw new ArgumentException("Expected 64 grayscale values", nameof(gray64));
        var sum = 0;
        foreach (var b in gray64) sum += b;
        var mean = sum / 64.0;
        ulong hash = 0;
        for (var i = 0; i < 64; i++)
            if (gray64[i] > mean) hash |= 1UL << i;
        return hash;
    }

    public static int Distance(ulong a, ulong b) => System.Numerics.BitOperations.PopCount(a ^ b);
}
