using AwakenFit.Domain.Combat;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

internal sealed class UserCombatConfiguration : IEntityTypeConfiguration<UserCombat>
{
    public void Configure(EntityTypeBuilder<UserCombat> b)
    {
        b.ToTable("UserCombats");
        b.HasKey(c => c.UserId);
        b.Property(c => c.Rank).HasMaxLength(2);
        b.Property(c => c.ClassKey).HasMaxLength(80);
        b.Property(c => c.Title).HasMaxLength(80);
        b.Property(c => c.Skills).AsJson().HasMaxLength(4000);
        b.Property(c => c.Equipped).AsJson().HasMaxLength(1000);
    }
}

internal sealed class BattleConfiguration : IEntityTypeConfiguration<Battle>
{
    public void Configure(EntityTypeBuilder<Battle> b)
    {
        b.ToTable("Battles");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasMaxLength(10);
        b.Property(x => x.SourceKey).HasMaxLength(80);
        b.Property(x => x.Week).HasMaxLength(10);
        b.HasIndex(x => new { x.UserId, x.Kind, x.Day });
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
    }
}

internal sealed class CodexEntryConfiguration : IEntityTypeConfiguration<CodexEntry>
{
    public void Configure(EntityTypeBuilder<CodexEntry> b)
    {
        b.ToTable("CodexEntries");
        b.HasKey(x => new { x.UserId, x.Kind, x.Key });
        b.Property(x => x.Kind).HasMaxLength(10);
        b.Property(x => x.Key).HasMaxLength(80);
    }
}

internal sealed class UserEventConfiguration : IEntityTypeConfiguration<UserEvent>
{
    public void Configure(EntityTypeBuilder<UserEvent> b)
    {
        b.ToTable("UserEvents");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.EventKey).HasMaxLength(80);
        b.HasIndex(x => new { x.UserId, x.Day }).IsUnique();
    }
}
