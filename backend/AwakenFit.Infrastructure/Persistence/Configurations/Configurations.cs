using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Diagnostics;
using AwakenFit.Domain.FeatureFlags;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Sessions;
using AwakenFit.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(u => u.PreferredLanguage).HasMaxLength(8);
        b.Property(u => u.GoogleSubject).HasMaxLength(64);
        b.HasIndex(u => u.GoogleSubject).IsUnique();
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AuditLogs");
        b.HasKey(a => a.Id);
        b.Property(a => a.ActorName).HasMaxLength(256).IsRequired();
        b.Property(a => a.Action).HasMaxLength(100).IsRequired();
        b.Property(a => a.EntityType).HasMaxLength(100).IsRequired();
        b.Property(a => a.EntityId).HasMaxLength(100);
        b.Property(a => a.IpAddress).HasMaxLength(64);
        b.HasIndex(a => a.CreatedAt);
        b.HasIndex(a => new { a.EntityType, a.EntityId });
        b.HasIndex(a => a.ActorUserId);
    }
}

internal sealed class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlag>
{
    public void Configure(EntityTypeBuilder<FeatureFlag> b)
    {
        b.ToTable("FeatureFlags");
        b.HasKey(f => f.Id);
        b.Property(f => f.Key).HasMaxLength(100).IsRequired();
        b.HasIndex(f => f.Key).IsUnique();
        b.Property(f => f.Description).HasMaxLength(500);
    }
}

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> b)
    {
        b.ToTable("UserSessions");
        b.HasKey(s => s.Id);
        b.Property(s => s.RefreshTokenHash).HasMaxLength(128).IsRequired();
        b.Property(s => s.PreviousRefreshTokenHash).HasMaxLength(128);
        b.Property(s => s.DeviceName).HasMaxLength(120);
        b.Property(s => s.Platform).HasMaxLength(20);
        b.Property(s => s.ApproximateLocation).HasMaxLength(120);
        b.Property(s => s.RevokedReason).HasMaxLength(60);
        b.HasIndex(s => s.RefreshTokenHash).IsUnique();
        b.HasIndex(s => s.PreviousRefreshTokenHash);
        b.HasIndex(s => s.UserId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ErrorLogConfiguration : IEntityTypeConfiguration<ErrorLog>
{
    public void Configure(EntityTypeBuilder<ErrorLog> b)
    {
        b.ToTable("ErrorLogs");
        b.HasKey(e => e.Id);
        b.Property(e => e.Source).HasConversion<string>().HasMaxLength(20);
        b.Property(e => e.Message).HasMaxLength(ErrorLog.MaxMessage).IsRequired();
        b.Property(e => e.StackTrace).HasMaxLength(ErrorLog.MaxStack);
        b.Property(e => e.Path).HasMaxLength(500);
        b.Property(e => e.TraceId).HasMaxLength(100);
        b.Property(e => e.AppVersion).HasMaxLength(40);
        b.Property(e => e.UserAgent).HasMaxLength(300);
        b.HasIndex(e => e.CreatedAt);
    }
}

internal sealed class AppVersionInfoConfiguration : IEntityTypeConfiguration<AppVersionInfo>
{
    public void Configure(EntityTypeBuilder<AppVersionInfo> b)
    {
        b.ToTable("AppVersionInfo");
        b.HasKey(v => v.Id);
        b.Property(v => v.Id).ValueGeneratedNever();
        b.Property(v => v.WebVersion).HasMaxLength(32).IsRequired();
        b.Property(v => v.MinNativeVersion).HasMaxLength(32).IsRequired();
        b.Property(v => v.LatestNativeVersion).HasMaxLength(32).IsRequired();
        b.Property(v => v.ApkUrl).HasMaxLength(1000);
        b.Property(v => v.ApkSha256).HasMaxLength(64);
        b.Property(v => v.Changelog).HasMaxLength(10000);
    }
}

internal sealed class MaintenanceStateConfiguration : IEntityTypeConfiguration<MaintenanceState>
{
    public void Configure(EntityTypeBuilder<MaintenanceState> b)
    {
        b.ToTable("MaintenanceState");
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).ValueGeneratedNever();
        b.Property(m => m.Message).HasMaxLength(500);
    }
}
