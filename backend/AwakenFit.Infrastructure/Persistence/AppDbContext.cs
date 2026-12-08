using AwakenFit.Domain.Motivation;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Photos;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Settings;
using AwakenFit.Domain.Templates;
using AwakenFit.Domain.Workouts;
using AwakenFit.Domain.Diagnostics;
using AwakenFit.Domain.FeatureFlags;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Sessions;
using AwakenFit.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public void DiscardChanges() => ChangeTracker.Clear();
    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<ErrorLog> ErrorLogs => Set<ErrorLog>();
    public DbSet<AppVersionInfo> AppVersionInfos => Set<AppVersionInfo>();
    public DbSet<MaintenanceState> MaintenanceStates => Set<MaintenanceState>();
    public DbSet<Sport> Sports => Set<Sport>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<Workout> Workouts => Set<Workout>();
    public DbSet<WorkoutTemplate> WorkoutTemplates => Set<WorkoutTemplate>();
    public DbSet<WorkoutPhoto> WorkoutPhotos => Set<WorkoutPhoto>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<UserProgress> UserProgress => Set<UserProgress>();
    public DbSet<WorkoutReward> WorkoutRewards => Set<WorkoutReward>();
    public DbSet<ProgressAdjustment> ProgressAdjustments => Set<ProgressAdjustment>();
    public DbSet<StatAllocation> StatAllocations => Set<StatAllocation>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<ContentDefinition> ContentDefinitions => Set<ContentDefinition>();
    public DbSet<UserMotivation> UserMotivations => Set<UserMotivation>();
    public DbSet<UserQuest> UserQuests => Set<UserQuest>();
    public DbSet<RewardGrant> RewardGrants => Set<RewardGrant>();
    public DbSet<UserGoal> UserGoals => Set<UserGoal>();
    public DbSet<RestDay> RestDays => Set<RestDay>();
    public DbSet<SleepLog> SleepLogs => Set<SleepLog>();
    public DbSet<AwakenFit.Domain.Character.UserCharacter> UserCharacters => Set<AwakenFit.Domain.Character.UserCharacter>();
    public DbSet<AwakenFit.Domain.Economy.InventoryItem> InventoryItems => Set<AwakenFit.Domain.Economy.InventoryItem>();
    public DbSet<AwakenFit.Domain.Economy.UserLoadout> UserLoadouts => Set<AwakenFit.Domain.Economy.UserLoadout>();
    public DbSet<AwakenFit.Domain.Economy.ActiveEffect> ActiveEffects => Set<AwakenFit.Domain.Economy.ActiveEffect>();
    public DbSet<AwakenFit.Domain.Economy.WalletTransaction> WalletTransactions => Set<AwakenFit.Domain.Economy.WalletTransaction>();
    public DbSet<AwakenFit.Domain.Economy.ItemDelivery> ItemDeliveries => Set<AwakenFit.Domain.Economy.ItemDelivery>();
    public DbSet<AwakenFit.Domain.Combat.UserCombat> UserCombats => Set<AwakenFit.Domain.Combat.UserCombat>();
    public DbSet<AwakenFit.Domain.Combat.Battle> Battles => Set<AwakenFit.Domain.Combat.Battle>();
    public DbSet<AwakenFit.Domain.Combat.CodexEntry> CodexEntries => Set<AwakenFit.Domain.Combat.CodexEntry>();
    public DbSet<AwakenFit.Domain.Combat.UserEvent> UserEvents => Set<AwakenFit.Domain.Combat.UserEvent>();
    public DbSet<AwakenFit.Domain.Social.Friendship> Friendships => Set<AwakenFit.Domain.Social.Friendship>();
    public DbSet<AwakenFit.Domain.Social.UserBlock> UserBlocks => Set<AwakenFit.Domain.Social.UserBlock>();
    public DbSet<AwakenFit.Domain.Social.Conversation> Conversations => Set<AwakenFit.Domain.Social.Conversation>();
    public DbSet<AwakenFit.Domain.Social.ConversationMember> ConversationMembers => Set<AwakenFit.Domain.Social.ConversationMember>();
    public DbSet<AwakenFit.Domain.Social.ChatMessage> ChatMessages => Set<AwakenFit.Domain.Social.ChatMessage>();
    public DbSet<AwakenFit.Domain.Social.MessageReport> MessageReports => Set<AwakenFit.Domain.Social.MessageReport>();
    public DbSet<AwakenFit.Domain.Social.FeedEvent> FeedEvents => Set<AwakenFit.Domain.Social.FeedEvent>();
    public DbSet<AwakenFit.Domain.Social.FeedReaction> FeedReactions => Set<AwakenFit.Domain.Social.FeedReaction>();
    public DbSet<AwakenFit.Domain.Notifications.Notification> Notifications => Set<AwakenFit.Domain.Notifications.Notification>();
    public DbSet<AwakenFit.Domain.Notifications.PushSubscription> PushSubscriptions => Set<AwakenFit.Domain.Notifications.PushSubscription>();
    public DbSet<AwakenFit.Domain.Users.AccountDeletion> AccountDeletions => Set<AwakenFit.Domain.Users.AccountDeletion>();
    public DbSet<AwakenFit.Domain.Operations.Announcement> Announcements => Set<AwakenFit.Domain.Operations.Announcement>();
    public DbSet<AwakenFit.Domain.Operations.BulkGrant> BulkGrants => Set<AwakenFit.Domain.Operations.BulkGrant>();
    public DbSet<AwakenFit.Domain.Operations.AdminJobReceipt> AdminJobReceipts => Set<AwakenFit.Domain.Operations.AdminJobReceipt>();
    public DbSet<AwakenFit.Domain.Operations.UserSanction> UserSanctions => Set<AwakenFit.Domain.Operations.UserSanction>();
    public DbSet<AwakenFit.Domain.Support.SupportTicket> SupportTickets => Set<AwakenFit.Domain.Support.SupportTicket>();
    public DbSet<AwakenFit.Domain.Support.SupportMessage> SupportMessages => Set<AwakenFit.Domain.Support.SupportMessage>();
    public DbSet<AwakenFit.Domain.Seasons.Season> Seasons => Set<AwakenFit.Domain.Seasons.Season>();
    public DbSet<AwakenFit.Domain.Seasons.SeasonEvent> SeasonEvents => Set<AwakenFit.Domain.Seasons.SeasonEvent>();
    public DbSet<AwakenFit.Domain.Workouts.WorkoutRoute> WorkoutRoutes => Set<AwakenFit.Domain.Workouts.WorkoutRoute>();
    public DbSet<AwakenFit.Domain.Body.BodyMeasurement> BodyMeasurements => Set<AwakenFit.Domain.Body.BodyMeasurement>();
    public DbSet<AwakenFit.Domain.Body.ProgressPhoto> ProgressPhotos => Set<AwakenFit.Domain.Body.ProgressPhoto>();
    public DbSet<AwakenFit.Domain.Competition.Guild> Guilds => Set<AwakenFit.Domain.Competition.Guild>();
    public DbSet<AwakenFit.Domain.Competition.GuildMember> GuildMembers => Set<AwakenFit.Domain.Competition.GuildMember>();
    public DbSet<AwakenFit.Domain.Competition.GuildJoinRequest> GuildJoinRequests => Set<AwakenFit.Domain.Competition.GuildJoinRequest>();
    public DbSet<AwakenFit.Domain.Competition.GuildRaid> GuildRaids => Set<AwakenFit.Domain.Competition.GuildRaid>();
    public DbSet<AwakenFit.Domain.Competition.RaidContribution> RaidContributions => Set<AwakenFit.Domain.Competition.RaidContribution>();
    public DbSet<AwakenFit.Domain.Competition.WorldBoss> WorldBosses => Set<AwakenFit.Domain.Competition.WorldBoss>();
    public DbSet<AwakenFit.Domain.Competition.WorldBossContribution> WorldBossContributions => Set<AwakenFit.Domain.Competition.WorldBossContribution>();
    public DbSet<AwakenFit.Domain.Competition.PvpProfile> PvpProfiles => Set<AwakenFit.Domain.Competition.PvpProfile>();
    public DbSet<AwakenFit.Domain.Competition.PvpMatch> PvpMatches => Set<AwakenFit.Domain.Competition.PvpMatch>();
    public DbSet<AwakenFit.Domain.Competition.Challenge> Challenges => Set<AwakenFit.Domain.Competition.Challenge>();
    public DbSet<AwakenFit.Domain.Competition.WorkoutTag> WorkoutTags => Set<AwakenFit.Domain.Competition.WorkoutTag>();
    public DbSet<AwakenFit.Domain.Competition.League> Leagues => Set<AwakenFit.Domain.Competition.League>();
    public DbSet<AwakenFit.Domain.Competition.UserAffiliation> UserAffiliations => Set<AwakenFit.Domain.Competition.UserAffiliation>();
    public DbSet<Files.StoredFile> StoredFiles => Set<Files.StoredFile>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        GuardAuditLog();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardAuditLog();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <summary>The audit log is append-only. A database trigger enforces the same rule (see migration).</summary>
    private void GuardAuditLog()
    {
        if (ChangeTracker.Entries<AuditLog>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit log entries cannot be modified or deleted.");
    }
}
