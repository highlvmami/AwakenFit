using AwakenFit.Domain.Character;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

internal sealed class UserCharacterConfiguration : IEntityTypeConfiguration<UserCharacter>
{
    public void Configure(EntityTypeBuilder<UserCharacter> b)
    {
        b.ToTable("UserCharacters");
        b.HasKey(c => c.UserId);
        b.Property(c => c.Appearance).AsJson().HasMaxLength(8000);
        b.Property(c => c.Looks).AsJson().HasMaxLength(80000);
    }
}
