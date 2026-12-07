using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

// Stage 13 — admin and operations (P1, P4, spec §10).

internal sealed class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> b)
    {
        b.ToTable("Announcements");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Title).AsJson().HasMaxLength(600);
        b.Property(x => x.Body).AsJson().HasMaxLength(8000);
        b.Property(x => x.Link).HasMaxLength(300);
        b.Property(x => x.Audience).AsJson().HasMaxLength(40_000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.Status, x.ScheduledAt });
        b.HasIndex(x => x.CreatedAt);
    }
}

internal sealed class BulkGrantConfiguration : IEntityTypeConfiguration<BulkGrant>
{
    public void Configure(EntityTypeBuilder<BulkGrant> b)
    {
        b.ToTable("BulkGrants");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ItemKey).HasMaxLength(80);
        b.Property(x => x.Reason).HasMaxLength(200);
        b.Property(x => x.Message).AsJson().HasMaxLength(2000);
        b.Property(x => x.Audience).AsJson().HasMaxLength(40_000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.Status, x.ScheduledAt });
        b.HasIndex(x => x.CreatedAt);
        b.Ignore(x => x.Reference);
    }
}

internal sealed class AdminJobReceiptConfiguration : IEntityTypeConfiguration<AdminJobReceipt>
{
    public void Configure(EntityTypeBuilder<AdminJobReceipt> b)
    {
        b.ToTable("AdminJobReceipts");
        b.HasKey(x => new { x.JobId, x.UserId });
        b.HasIndex(x => new { x.UserId, x.Matched });
    }
}

internal sealed class UserSanctionConfiguration : IEntityTypeConfiguration<UserSanction>
{
    public void Configure(EntityTypeBuilder<UserSanction> b)
    {
        b.ToTable("UserSanctions");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Reason).HasMaxLength(UserSanction.ReasonMax);
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.Ignore(x => x.LockoutEnd);
    }
}

internal sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> b)
    {
        b.ToTable("SupportTickets");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Subject).HasMaxLength(SupportTicket.SubjectMax);
        b.Property(x => x.Page).HasMaxLength(200);
        b.Property(x => x.AppVersion).HasMaxLength(40);
        b.Property(x => x.Platform).HasMaxLength(40);
        b.Property(x => x.ScreenshotPath).HasMaxLength(300);
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.HasIndex(x => new { x.Status, x.UpdatedAt });
        b.HasMany(x => x.Messages).WithOne().HasForeignKey(m => m.TicketId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SupportMessageConfiguration : IEntityTypeConfiguration<SupportMessage>
{
    public void Configure(EntityTypeBuilder<SupportMessage> b)
    {
        b.ToTable("SupportMessages");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Body).HasMaxLength(SupportTicket.BodyMax);
        b.HasIndex(x => new { x.TicketId, x.CreatedAt });
    }
}

// Stage 14 — G8 account deletion requests.
internal sealed class AccountDeletionConfiguration : IEntityTypeConfiguration<AwakenFit.Domain.Users.AccountDeletion>
{
    public void Configure(EntityTypeBuilder<AwakenFit.Domain.Users.AccountDeletion> b)
    {
        b.ToTable("AccountDeletions");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.UserId, x.RequestedAt });
        b.HasIndex(x => x.ScheduledFor);
        b.Ignore(x => x.IsPending);
    }
}
