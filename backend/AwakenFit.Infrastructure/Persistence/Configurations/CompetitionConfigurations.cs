using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Workouts;
using AwakenFit.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AwakenFit.Infrastructure.Persistence.Configurations;

// Stage 10 — guilds (D2), raids (D5), world boss (J7), PvP (D4), challenges (D7), halı saha tags and school/city leagues (L6).

internal sealed class GuildConfiguration : IEntityTypeConfiguration<Guild>
{
    public void Configure(EntityTypeBuilder<Guild> b)
    {
        b.ToTable("Guilds");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Guild.NameMax);
        b.Property(x => x.NormalizedName).HasMaxLength(Guild.NameMax);
        b.HasIndex(x => x.NormalizedName).IsUnique();
        b.Property(x => x.Tag).HasMaxLength(Guild.TagMax);
        b.Property(x => x.Description).HasMaxLength(Guild.DescriptionMax);
        b.Property(x => x.Icon).HasMaxLength(16);
        b.Property(x => x.JoinPolicy).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(x => x.TotalXp);
    }
}

internal sealed class GuildMemberConfiguration : IEntityTypeConfiguration<GuildMember>
{
    public void Configure(EntityTypeBuilder<GuildMember> b)
    {
        b.ToTable("GuildMembers");
        // One guild per user.
        b.HasKey(x => x.UserId);
        b.HasIndex(x => x.GuildId);
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(10);
        b.HasOne<Guild>().WithMany().HasForeignKey(x => x.GuildId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class GuildJoinRequestConfiguration : IEntityTypeConfiguration<GuildJoinRequest>
{
    public void Configure(EntityTypeBuilder<GuildJoinRequest> b)
    {
        b.ToTable("GuildJoinRequests");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        b.HasIndex(x => new { x.GuildId, x.Status });
        b.HasIndex(x => new { x.UserId, x.Status });
        b.HasOne<Guild>().WithMany().HasForeignKey(x => x.GuildId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class GuildRaidConfiguration : IEntityTypeConfiguration<GuildRaid>
{
    public void Configure(EntityTypeBuilder<GuildRaid> b)
    {
        b.ToTable("GuildRaids");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.BossKey).HasMaxLength(40);
        b.Property(x => x.Name).AsJson().HasMaxLength(400);
        b.Property(x => x.Icon).HasMaxLength(16);
        b.Property(x => x.Reward).AsJson().HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(x => new { x.GuildId, x.Status });
        b.HasIndex(x => new { x.Status, x.EndsAt });
        b.HasOne<Guild>().WithMany().HasForeignKey(x => x.GuildId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RaidContributionConfiguration : IEntityTypeConfiguration<RaidContribution>
{
    public void Configure(EntityTypeBuilder<RaidContribution> b)
    {
        b.ToTable("RaidContributions");
        b.HasKey(x => new { x.RaidId, x.UserId });
        b.HasIndex(x => x.UserId);
        b.HasOne<GuildRaid>().WithMany().HasForeignKey(x => x.RaidId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WorldBossConfiguration : IEntityTypeConfiguration<WorldBoss>
{
    public void Configure(EntityTypeBuilder<WorldBoss> b)
    {
        b.ToTable("WorldBosses");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).AsJson().HasMaxLength(400);
        b.Property(x => x.Description).AsJson().HasMaxLength(1000);
        b.Property(x => x.Icon).HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(x => new { x.Status, x.StartsAt });
    }
}

internal sealed class WorldBossContributionConfiguration : IEntityTypeConfiguration<WorldBossContribution>
{
    public void Configure(EntityTypeBuilder<WorldBossContribution> b)
    {
        b.ToTable("WorldBossContributions");
        b.HasKey(x => new { x.BossId, x.UserId });
        b.HasIndex(x => x.UserId);
        b.HasOne<WorldBoss>().WithMany().HasForeignKey(x => x.BossId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PvpProfileConfiguration : IEntityTypeConfiguration<PvpProfile>
{
    public void Configure(EntityTypeBuilder<PvpProfile> b)
    {
        b.ToTable("PvpProfiles");
        b.HasKey(x => x.UserId);
        b.HasIndex(x => x.Rating);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PvpMatchConfiguration : IEntityTypeConfiguration<PvpMatch>
{
    public void Configure(EntityTypeBuilder<PvpMatch> b)
    {
        b.ToTable("PvpMatches");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Result).HasConversion<string>().HasMaxLength(6);
        b.HasIndex(x => new { x.AttackerId, x.Day });
        b.HasIndex(x => x.DefenderId);
        b.HasIndex(x => x.BattleId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AttackerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DefenderId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ChallengeConfiguration : IEntityTypeConfiguration<Challenge>
{
    public void Configure(EntityTypeBuilder<Challenge> b)
    {
        b.ToTable("Challenges");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Metric).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.Message).HasMaxLength(Challenge.MessageMax);
        b.HasIndex(x => new { x.ChallengerId, x.Status });
        b.HasIndex(x => new { x.OpponentId, x.Status });
        b.HasIndex(x => new { x.Status, x.EndsAt });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ChallengerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.OpponentId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WorkoutTagConfiguration : IEntityTypeConfiguration<WorkoutTag>
{
    public void Configure(EntityTypeBuilder<WorkoutTag> b)
    {
        b.ToTable("WorkoutTags");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(x => new { x.WorkoutId, x.TaggedUserId }).IsUnique();
        b.HasIndex(x => new { x.TaggedUserId, x.Status });
        b.HasOne<Workout>().WithMany().HasForeignKey(x => x.WorkoutId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.TaggedUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class LeagueConfiguration : IEntityTypeConfiguration<League>
{
    public void Configure(EntityTypeBuilder<League> b)
    {
        b.ToTable("Leagues");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(8);
        b.Property(x => x.Name).HasMaxLength(League.NameMax);
        b.Property(x => x.NormalizedName).HasMaxLength(League.NameMax);
        b.HasIndex(x => new { x.Kind, x.NormalizedName }).IsUnique();
    }
}

internal sealed class UserAffiliationConfiguration : IEntityTypeConfiguration<UserAffiliation>
{
    public void Configure(EntityTypeBuilder<UserAffiliation> b)
    {
        b.ToTable("UserAffiliations");
        b.HasKey(x => x.UserId);
        b.HasIndex(x => x.SchoolId);
        b.HasIndex(x => x.CityId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<League>().WithMany().HasForeignKey(x => x.SchoolId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<League>().WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.SetNull);
    }
}
