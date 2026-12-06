using AwakenFit.Domain.Economy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

internal sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
{
    public void Configure(EntityTypeBuilder<InventoryItem> b)
    {
        b.ToTable("InventoryItems");
        b.HasKey(i => i.Id);
        b.Property(i => i.Id).ValueGeneratedNever();
        b.Property(i => i.ItemKey).HasMaxLength(80);
        b.Property(i => i.Source).HasMaxLength(20);
        b.HasIndex(i => new { i.UserId, i.ItemKey });
    }
}

internal sealed class UserLoadoutConfiguration : IEntityTypeConfiguration<UserLoadout>
{
    public void Configure(EntityTypeBuilder<UserLoadout> b)
    {
        b.ToTable("UserLoadouts");
        b.HasKey(l => l.UserId);
        b.Property(l => l.Equipped).AsJson().HasMaxLength(2000);
        b.Property(l => l.Cosmetics).AsJson().HasMaxLength(2000);
    }
}

internal sealed class ActiveEffectConfiguration : IEntityTypeConfiguration<ActiveEffect>
{
    public void Configure(EntityTypeBuilder<ActiveEffect> b)
    {
        b.ToTable("ActiveEffects");
        b.HasKey(e => e.Id);
        b.Property(e => e.Id).ValueGeneratedNever();
        b.Property(e => e.ItemKey).HasMaxLength(80);
        b.Property(e => e.Type).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(e => new { e.UserId, e.EndsAt });
    }
}

internal sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> b)
    {
        b.ToTable("WalletTransactions");
        b.HasKey(t => t.Id);
        b.Property(t => t.Id).ValueGeneratedNever();
        b.Property(t => t.Reason).HasMaxLength(20);
        b.Property(t => t.Ref).HasMaxLength(80);
        b.HasIndex(t => new { t.UserId, t.Day });
        b.HasIndex(t => t.CreatedAt);
    }
}

internal sealed class ItemDeliveryConfiguration : IEntityTypeConfiguration<ItemDelivery>
{
    public void Configure(EntityTypeBuilder<ItemDelivery> b)
    {
        b.ToTable("ItemDeliveries");
        b.HasKey(d => new { d.UserId, d.GrantIdentity });
        b.Property(d => d.GrantIdentity).HasMaxLength(160);
    }
}
