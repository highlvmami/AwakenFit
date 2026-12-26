namespace AwakenFit.Domain.Body;

/// <summary>Measured values in metric units (I10: the app converts for display).</summary>
public sealed record MeasurementValues(
    double? WeightKg,
    double? BodyFatPercent,
    double? NeckCm,
    double? ChestCm,
    double? WaistCm,
    double? HipsCm,
    double? ArmCm,
    double? ThighCm,
    double? CalfCm);

/// <summary>
/// F2 — one day's body measurements. Private: only the user sees them (no friend, feed or admin view; the admin "view as
/// user" mode P2 does not open them either).
/// </summary>
public class BodyMeasurement
{
    public const int NoteMax = 200;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public DateOnly MeasuredOn { get; private set; }
    public double? WeightKg { get; private set; }
    public double? BodyFatPercent { get; private set; }
    public double? NeckCm { get; private set; }
    public double? ChestCm { get; private set; }
    public double? WaistCm { get; private set; }
    public double? HipsCm { get; private set; }
    public double? ArmCm { get; private set; }
    public double? ThighCm { get; private set; }
    public double? CalfCm { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private BodyMeasurement() { }

    public static BodyMeasurement Create(Guid userId, DateOnly day, MeasurementValues values, string? note, DateTimeOffset now)
    {
        var m = new BodyMeasurement { UserId = userId, MeasuredOn = day, CreatedAt = now };
        m.Set(values, note, now);
        return m;
    }

    public void Set(MeasurementValues v, string? note, DateTimeOffset now)
    {
        static double? Check(string name, double? value, double min, double max)
        {
            if (value is null) return null;
            if (double.IsNaN(value.Value) || value < min || value > max)
                throw new DomainException($"{name} must be between {min} and {max}", "MEASUREMENT_INVALID");
            return Math.Round(value.Value, 1);
        }

        var weight = Check("Weight", v.WeightKg, 20, 400);
        var fat = Check("Body fat", v.BodyFatPercent, 2, 70);
        var neck = Check("Neck", v.NeckCm, 15, 80);
        var chest = Check("Chest", v.ChestCm, 40, 250);
        var waist = Check("Waist", v.WaistCm, 30, 250);
        var hips = Check("Hips", v.HipsCm, 40, 250);
        var arm = Check("Arm", v.ArmCm, 10, 100);
        var thigh = Check("Thigh", v.ThighCm, 20, 150);
        var calf = Check("Calf", v.CalfCm, 15, 80);
        if (new[] { weight, fat, neck, chest, waist, hips, arm, thigh, calf }.All(x => x is null))
            throw new DomainException("Enter at least one measurement", "MEASUREMENT_EMPTY");
        var n = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (n is { Length: > NoteMax }) throw new DomainException($"Note must be at most {NoteMax} characters", "MEASUREMENT_INVALID");

        (WeightKg, BodyFatPercent, NeckCm, ChestCm, WaistCm, HipsCm, ArmCm, ThighCm, CalfCm) = (weight, fat, neck, chest, waist, hips, arm, thigh, calf);
        Note = n;
        UpdatedAt = now;
    }

    public MeasurementValues Values => new(WeightKg, BodyFatPercent, NeckCm, ChestCm, WaistCm, HipsCm, ArmCm, ThighCm, CalfCm);
}

public enum PhotoPose { Front, Side, Back, Other }

/// <summary>
/// F2 — a progress photo. Hidden by default and only ever shown to its owner. The file is encrypted at rest (AES-256-GCM,
/// per-file nonce); EXIF/GPS is stripped before encryption.
/// </summary>
public class ProgressPhoto
{
    public const int NoteMax = 200;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public DateOnly TakenOn { get; private set; }
    public PhotoPose Pose { get; private set; }
    public string? Note { get; private set; }
    public string Path { get; private set; } = string.Empty;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public long SizeBytes { get; private set; }
    public byte[] Nonce { get; private set; } = [];
    public byte[] Tag { get; private set; } = [];
    public int KeyVersion { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private ProgressPhoto() { }

    public static ProgressPhoto Create(Guid id, Guid userId, DateOnly takenOn, PhotoPose pose, string? note, string path, int width, int height,
        long sizeBytes, byte[] nonce, byte[] tag, int keyVersion, DateTimeOffset now)
    {
        var n = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (n is { Length: > NoteMax }) throw new DomainException($"Note must be at most {NoteMax} characters", "PHOTO_INVALID");
        return new ProgressPhoto
        {
            Id = id, UserId = userId, TakenOn = takenOn, Pose = pose, Note = n, Path = path, Width = width, Height = height, SizeBytes = sizeBytes,
            Nonce = nonce, Tag = tag, KeyVersion = keyVersion, CreatedAt = now,
        };
    }
}
