using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

internal sealed class ContentDefinitionConfiguration : IEntityTypeConfiguration<ContentDefinition>
{
    public void Configure(EntityTypeBuilder<ContentDefinition> b)
    {
        b.ToTable("ContentDefinitions");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.Property(c => c.Type).HasMaxLength(20);
        b.Property(c => c.Key).HasMaxLength(60);
        b.Property(c => c.Json).HasMaxLength(20000);
        b.HasIndex(c => new { c.Type, c.Key }).IsUnique();
    }
}

internal sealed class UserMotivationConfiguration : IEntityTypeConfiguration<UserMotivation>
{
    public void Configure(EntityTypeBuilder<UserMotivation> b)
    {
        b.ToTable("UserMotivations");
        b.HasKey(m => m.UserId);
        b.Property(m => m.UserId).ValueGeneratedNever();
    }
}

internal sealed class UserQuestConfiguration : IEntityTypeConfiguration<UserQuest>
{
    public void Configure(EntityTypeBuilder<UserQuest> b)
    {
        b.ToTable("UserQuests");
        b.HasKey(q => q.Id);
        b.Property(q => q.Id).ValueGeneratedNever();
        b.HasIndex(q => new { q.UserId, q.PeriodStart });
        b.HasIndex(q => new { q.UserId, q.Closed });
        b.Property(q => q.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(q => q.Metric).HasConversion<string>().HasMaxLength(40);
        b.Property(q => q.Name).AsJson().HasMaxLength(400);
        b.Property(q => q.Description).AsJson().HasMaxLength(1000);
        b.Property(q => q.Icon).HasMaxLength(16);
        b.Property(q => q.Filter).AsJson().HasMaxLength(400);
        b.Property(q => q.Reward).AsJson().HasMaxLength(1000);
    }
}

internal sealed class RewardGrantConfiguration : IEntityTypeConfiguration<RewardGrant>
{
    public void Configure(EntityTypeBuilder<RewardGrant> b)
    {
        b.ToTable("RewardGrants");
        b.HasKey(g => g.Id);
        b.Property(g => g.Id).ValueGeneratedNever();
        b.Property(g => g.Kind).HasMaxLength(20);
        b.Property(g => g.Key).HasMaxLength(60);
        b.Property(g => g.StatProgress).AsJson().HasMaxLength(1000);
        b.Property(g => g.Items).AsJson().HasMaxLength(1000);
        b.HasIndex(g => new { g.UserId, g.Kind, g.SourceId, g.Key }).IsUnique();
        b.Ignore(g => g.Identity);
    }
}

internal sealed class UserGoalConfiguration : IEntityTypeConfiguration<UserGoal>
{
    public void Configure(EntityTypeBuilder<UserGoal> b)
    {
        b.ToTable("UserGoals");
        b.HasKey(g => g.Id);
        b.Property(g => g.Id).ValueGeneratedNever();
        b.HasIndex(g => new { g.UserId, g.Status });
        b.Property(g => g.Title).HasMaxLength(80);
        b.Property(g => g.Metric).HasConversion<string>().HasMaxLength(40);
        b.Property(g => g.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(g => g.Filter).AsJson().HasMaxLength(400);
    }
}

internal sealed class RestDayConfiguration : IEntityTypeConfiguration<RestDay>
{
    public void Configure(EntityTypeBuilder<RestDay> b)
    {
        b.ToTable("RestDays");
        b.HasKey(r => new { r.UserId, r.Day });
    }
}

internal sealed class SleepLogConfiguration : IEntityTypeConfiguration<SleepLog>
{
    public void Configure(EntityTypeBuilder<SleepLog> b)
    {
        b.ToTable("SleepLogs");
        b.HasKey(s => new { s.UserId, s.Day });
    }
}
