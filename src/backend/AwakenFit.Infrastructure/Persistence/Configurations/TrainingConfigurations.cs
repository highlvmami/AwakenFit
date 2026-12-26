using System.Text.Json;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Photos;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Settings;
using AwakenFit.Domain.Templates;
using AwakenFit.Domain.Workouts;
using AwakenFit.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

/// <summary>Small value objects and collections are stored as JSON text columns (portable across providers).</summary>
internal static class JsonColumn
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static PropertyBuilder<T> AsJson<T>(this PropertyBuilder<T> property) where T : class
    {
        var comparer = new ValueComparer<T>(
            (a, b) => JsonSerializer.Serialize(a, Options) == JsonSerializer.Serialize(b, Options),
            v => JsonSerializer.Serialize(v, Options).GetHashCode(),
            v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Options), Options)!);
        property.HasConversion(
            v => JsonSerializer.Serialize(v, Options),
            v => JsonSerializer.Deserialize<T>(v, Options)!,
            comparer);
        return property;
    }
}

internal sealed class SportConfiguration : IEntityTypeConfiguration<Sport>
{
    public void Configure(EntityTypeBuilder<Sport> b)
    {
        b.ToTable("Sports");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Key).HasMaxLength(60).IsRequired();
        b.HasIndex(s => s.Key).IsUnique();
        b.Property(s => s.Name).AsJson().HasMaxLength(400);
        b.Property(s => s.Icon).HasMaxLength(16);
        b.Property(s => s.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.LoggingMode).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.StatWeights).AsJson().HasMaxLength(400);
        b.Property(s => s.Muscles).AsJson().HasMaxLength(400);
    }
}

internal sealed class ExerciseConfiguration : IEntityTypeConfiguration<Exercise>
{
    public void Configure(EntityTypeBuilder<Exercise> b)
    {
        b.ToTable("Exercises");
        b.HasKey(e => e.Id);
        b.Property(e => e.Id).ValueGeneratedNever();
        b.Property(e => e.Key).HasMaxLength(60).IsRequired();
        b.HasIndex(e => e.Key).IsUnique();
        b.HasIndex(e => e.SportId);
        b.HasOne<Sport>().WithMany().HasForeignKey(e => e.SportId).OnDelete(DeleteBehavior.Restrict);
        b.Property(e => e.Name).AsJson().HasMaxLength(400);
        b.Property(e => e.Description).AsJson().HasMaxLength(4200);
        b.Property(e => e.FormTips).AsJson().HasMaxLength(8200);
        b.Property(e => e.CommonMistakes).AsJson().HasMaxLength(8200);
        b.Property(e => e.Tracking).HasConversion<string>().HasMaxLength(20);
        b.Property(e => e.PrimaryMuscles).AsJson().HasMaxLength(400);
        b.Property(e => e.SecondaryMuscles).AsJson().HasMaxLength(400);
        b.Property(e => e.Equipment).HasMaxLength(60);
        b.Property(e => e.MediaUrl).HasMaxLength(500);
        b.Property(e => e.StatWeights).AsJson().HasMaxLength(400);
    }
}

internal sealed class WorkoutConfiguration : IEntityTypeConfiguration<Workout>
{
    public void Configure(EntityTypeBuilder<Workout> b)
    {
        b.ToTable("Workouts");
        b.HasKey(w => w.Id);
        b.Property(w => w.Id).ValueGeneratedNever();
        b.Property(w => w.ClientId).HasMaxLength(64).IsRequired();
        b.HasIndex(w => new { w.UserId, w.ClientId }).IsUnique();
        b.HasIndex(w => new { w.UserId, w.StartedAt });
        b.HasIndex(w => w.ReviewStatus);
        b.HasIndex(w => w.TaggedFromWorkoutId);
        // Stage 11 — I11 weather snapshot (no location) and its bonus key.
        b.Property(w => w.Weather).AsJson().HasMaxLength(400);
        b.Property(w => w.WeatherBonusKey).HasMaxLength(40);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Sport>().WithMany().HasForeignKey(w => w.SportId).OnDelete(DeleteBehavior.Restrict);
        b.Property(w => w.Intensity).HasConversion<string>().HasMaxLength(20);
        b.Property(w => w.ReviewStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(w => w.ReviewReason).HasMaxLength(200);
        b.Property(w => w.Notes).HasMaxLength(Workout.MaxNotesLength);
        b.Property(w => w.TimeZoneId).HasMaxLength(64);
        b.Ignore(w => w.VolumeKg);
        b.HasMany(w => w.Exercises).WithOne().HasForeignKey("WorkoutId").IsRequired().OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WorkoutExerciseConfiguration : IEntityTypeConfiguration<WorkoutExercise>
{
    public void Configure(EntityTypeBuilder<WorkoutExercise> b)
    {
        b.ToTable("WorkoutExercises");
        b.HasKey(e => e.Id);
        b.Property(e => e.Id).ValueGeneratedNever();
        b.HasIndex(e => e.ExerciseId);
        b.HasOne<Exercise>().WithMany().HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        b.Property(e => e.GroupKey).HasMaxLength(32);
        b.Property(e => e.GroupType).HasConversion<string>().HasMaxLength(20);
        b.Property(e => e.Notes).HasMaxLength(500);
        b.HasMany(e => e.Sets).WithOne().HasForeignKey("WorkoutExerciseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WorkoutSetConfiguration : IEntityTypeConfiguration<WorkoutSet>
{
    public void Configure(EntityTypeBuilder<WorkoutSet> b)
    {
        b.ToTable("WorkoutSets");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
    }
}

internal sealed class WorkoutTemplateConfiguration : IEntityTypeConfiguration<WorkoutTemplate>
{
    public void Configure(EntityTypeBuilder<WorkoutTemplate> b)
    {
        b.ToTable("WorkoutTemplates");
        b.HasKey(t => t.Id);
        b.Property(t => t.Id).ValueGeneratedNever();
        b.HasIndex(t => t.OwnerId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.OwnerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Sport>().WithMany().HasForeignKey(t => t.SportId).OnDelete(DeleteBehavior.Restrict);
        b.Property(t => t.Name).AsJson().HasMaxLength(400);
        b.Property(t => t.Description).AsJson().HasMaxLength(2200);
        b.Property(t => t.ProgramKey).HasMaxLength(60);
        b.Property(t => t.ProgramName).AsJson().HasMaxLength(400);
        b.Ignore(t => t.IsBuiltIn);
        b.HasMany(t => t.Items).WithOne().HasForeignKey("TemplateId").IsRequired().OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TemplateItemConfiguration : IEntityTypeConfiguration<TemplateItem>
{
    public void Configure(EntityTypeBuilder<TemplateItem> b)
    {
        b.ToTable("WorkoutTemplateItems");
        b.HasKey(i => i.Id);
        b.Property(i => i.Id).ValueGeneratedNever();
        b.HasOne<Exercise>().WithMany().HasForeignKey(i => i.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        b.Property(i => i.GroupKey).HasMaxLength(32);
        b.Property(i => i.GroupType).HasConversion<string>().HasMaxLength(20);
    }
}

internal sealed class WorkoutPhotoConfiguration : IEntityTypeConfiguration<WorkoutPhoto>
{
    public void Configure(EntityTypeBuilder<WorkoutPhoto> b)
    {
        b.ToTable("WorkoutPhotos");
        b.HasKey(p => p.Id);
        b.Property(p => p.Id).ValueGeneratedNever();
        b.Property(p => p.StoragePath).HasMaxLength(300).IsRequired();
        b.Property(p => p.Sha256).HasMaxLength(64).IsRequired();
        b.HasIndex(p => p.Sha256).IsUnique();
        b.Property(p => p.AverageHash).HasConversion(v => unchecked((long)v), v => unchecked((ulong)v));
        b.HasIndex(p => new { p.UserId, p.CreatedAt });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class UserSettingsConfiguration : IEntityTypeConfiguration<UserSettings>
{
    public void Configure(EntityTypeBuilder<UserSettings> b)
    {
        b.ToTable("UserSettings");
        b.HasKey(s => s.UserId);
        b.HasOne<ApplicationUser>().WithOne().HasForeignKey<UserSettings>(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(s => s.WeightUnit).HasConversion<string>().HasMaxLength(4);
        b.Property(s => s.DistanceUnit).HasConversion<string>().HasMaxLength(4);
        b.Property(s => s.AvailablePlatesKg).AsJson().HasMaxLength(400);
        b.Property(s => s.RestOverrides).AsJson().HasMaxLength(12000);
        b.Property(s => s.TimeZoneId).HasMaxLength(64);
        b.Property(s => s.Ui).AsJson().HasMaxLength(1000);
        b.Property(s => s.Notifications).AsJson().HasMaxLength(2000);
    }
}

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> b)
    {
        b.ToTable("SystemSettings");
        b.HasKey(s => s.Key);
        b.Property(s => s.Key).HasMaxLength(60);
        b.Property(s => s.Json).HasMaxLength(20000).IsRequired();
        b.Property(s => s.UpdatedBy).HasMaxLength(256);
    }
}

internal sealed class UserProgressConfiguration : IEntityTypeConfiguration<UserProgress>
{
    public void Configure(EntityTypeBuilder<UserProgress> b)
    {
        b.ToTable("UserProgress");
        b.HasKey(p => p.UserId);
        b.Property(p => p.UserId).ValueGeneratedNever();
        b.Property(p => p.TrainingProgress).AsJson().HasMaxLength(1000);
        b.Property(p => p.Allocated).AsJson().HasMaxLength(1000);
        // J5 — prestige history.
        b.Property(p => p.Prestiges).AsJson().HasMaxLength(4000);
    }
}

internal sealed class WorkoutRewardConfiguration : IEntityTypeConfiguration<WorkoutReward>
{
    public void Configure(EntityTypeBuilder<WorkoutReward> b)
    {
        b.ToTable("WorkoutRewards");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.HasIndex(r => r.WorkoutId).IsUnique();
        b.HasIndex(r => new { r.UserId, r.StartedAt });
        b.Property(r => r.HeldReason).HasMaxLength(40);
        b.Property(r => r.StatProgress).AsJson().HasMaxLength(1000);
        b.Property(r => r.Contributions).AsJson();
        b.Property(r => r.Records).AsJson();
        b.Property(r => r.MuscleLoads).AsJson().HasMaxLength(2000);
        b.HasOne<Workout>().WithOne().HasForeignKey<WorkoutReward>(r => r.WorkoutId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ProgressAdjustmentConfiguration : IEntityTypeConfiguration<ProgressAdjustment>
{
    public void Configure(EntityTypeBuilder<ProgressAdjustment> b)
    {
        b.ToTable("ProgressAdjustments");
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).ValueGeneratedNever();
        b.HasIndex(a => a.UserId);
        b.Property(a => a.StatProgress).AsJson().HasMaxLength(1000);
        b.Property(a => a.Reason).HasMaxLength(200);
        b.Property(a => a.Actor).HasMaxLength(64);
    }
}

internal sealed class StatAllocationConfiguration : IEntityTypeConfiguration<StatAllocation>
{
    public void Configure(EntityTypeBuilder<StatAllocation> b)
    {
        b.ToTable("StatAllocations");
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).ValueGeneratedNever();
        b.HasIndex(a => a.UserId);
        b.Property(a => a.Points).AsJson().HasMaxLength(400);
    }
}

internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> b)
    {
        b.ToTable("UserProfiles");
        b.HasKey(p => p.UserId);
        b.Property(p => p.UserId).ValueGeneratedNever();
        b.Property(p => p.Bio).HasMaxLength(UserProfile.MaxBioLength);
        b.Property(p => p.FavoriteSportIds).AsJson().HasMaxLength(400);
        b.Property(p => p.AvatarPath).HasMaxLength(200);
        b.Property(p => p.Visibility).HasConversion<string>().HasMaxLength(16);
        b.Property(p => p.InviteCode).HasMaxLength(16);
        b.HasIndex(p => p.InviteCode).IsUnique();
        b.HasIndex(p => p.InvitedById);
        b.Property(p => p.Sharing).AsJson().HasMaxLength(400);
    }
}

// Stage 11 — B1 routes and F2 body data.

internal sealed class WorkoutRouteConfiguration : IEntityTypeConfiguration<WorkoutRoute>
{
    public void Configure(EntityTypeBuilder<WorkoutRoute> b)
    {
        b.ToTable("WorkoutRoutes");
        b.HasKey(x => x.WorkoutId);
        b.HasIndex(x => x.UserId);
        b.Property(x => x.Points).AsJson();
        b.HasOne<Workout>().WithOne().HasForeignKey<WorkoutRoute>(x => x.WorkoutId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BodyMeasurementConfiguration : IEntityTypeConfiguration<AwakenFit.Domain.Body.BodyMeasurement>
{
    public void Configure(EntityTypeBuilder<AwakenFit.Domain.Body.BodyMeasurement> b)
    {
        b.ToTable("BodyMeasurements");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.MeasuredOn }).IsUnique();
        b.Property(x => x.Note).HasMaxLength(AwakenFit.Domain.Body.BodyMeasurement.NoteMax);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ProgressPhotoConfiguration : IEntityTypeConfiguration<AwakenFit.Domain.Body.ProgressPhoto>
{
    public void Configure(EntityTypeBuilder<AwakenFit.Domain.Body.ProgressPhoto> b)
    {
        b.ToTable("ProgressPhotos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.TakenOn });
        b.Property(x => x.Pose).HasConversion<string>().HasMaxLength(8);
        b.Property(x => x.Note).HasMaxLength(AwakenFit.Domain.Body.ProgressPhoto.NoteMax);
        b.Property(x => x.Path).HasMaxLength(200);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

// Stage 12 — seasons and events (F1, E4).

internal sealed class SeasonConfiguration : IEntityTypeConfiguration<AwakenFit.Domain.Seasons.Season>
{
    public void Configure(EntityTypeBuilder<AwakenFit.Domain.Seasons.Season> b)
    {
        b.ToTable("Seasons");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Key).HasMaxLength(40);
        b.HasIndex(x => x.Key).IsUnique();
        b.HasIndex(x => new { x.StartsAt, x.EndsAt });
        b.Property(x => x.Name).AsJson().HasMaxLength(400);
        b.Property(x => x.Description).AsJson().HasMaxLength(2000);
        b.Property(x => x.Icon).HasMaxLength(16);
        b.Property(x => x.Color).HasMaxLength(7);
        b.Property(x => x.Tiers).AsJson();
        b.Property(x => x.RepeatReward).AsJson().HasMaxLength(1000);
    }
}

internal sealed class SeasonEventConfiguration : IEntityTypeConfiguration<AwakenFit.Domain.Seasons.SeasonEvent>
{
    public void Configure(EntityTypeBuilder<AwakenFit.Domain.Seasons.SeasonEvent> b)
    {
        b.ToTable("SeasonEvents");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Key).HasMaxLength(40);
        b.HasIndex(x => x.Key).IsUnique();
        b.HasIndex(x => new { x.StartsAt, x.EndsAt });
        b.Property(x => x.Name).AsJson().HasMaxLength(400);
        b.Property(x => x.Description).AsJson().HasMaxLength(2000);
        b.Property(x => x.Icon).HasMaxLength(16);
        b.Property(x => x.Color).HasMaxLength(7);
        b.Property(x => x.Quests).AsJson();
        b.HasOne<AwakenFit.Domain.Seasons.Season>().WithMany().HasForeignKey(x => x.SeasonId).OnDelete(DeleteBehavior.SetNull);
    }
}
