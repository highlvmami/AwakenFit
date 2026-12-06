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
