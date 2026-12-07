using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Diagnostics;
using AwakenFit.Domain.FeatureFlags;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Photos;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Sessions;
using AwakenFit.Domain.Settings;
using AwakenFit.Domain.Templates;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Common;

/// <summary>Persistence abstraction used by application services (implemented by Infrastructure's AppDbContext).</summary>
public interface IAppDbContext
{
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<FeatureFlag> FeatureFlags { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<ErrorLog> ErrorLogs { get; }
    DbSet<AppVersionInfo> AppVersionInfos { get; }
    DbSet<MaintenanceState> MaintenanceStates { get; }

    DbSet<Sport> Sports { get; }
    DbSet<Exercise> Exercises { get; }
    DbSet<Workout> Workouts { get; }
    DbSet<WorkoutTemplate> WorkoutTemplates { get; }
    DbSet<WorkoutPhoto> WorkoutPhotos { get; }
    DbSet<UserSettings> UserSettings { get; }
    DbSet<SystemSetting> SystemSettings { get; }

    DbSet<UserProgress> UserProgress { get; }
    DbSet<WorkoutReward> WorkoutRewards { get; }
    DbSet<ProgressAdjustment> ProgressAdjustments { get; }
    DbSet<StatAllocation> StatAllocations { get; }
    DbSet<UserProfile> UserProfiles { get; }

    DbSet<ContentDefinition> ContentDefinitions { get; }
    DbSet<UserMotivation> UserMotivations { get; }
    DbSet<UserQuest> UserQuests { get; }
    DbSet<RewardGrant> RewardGrants { get; }
    DbSet<AwakenFit.Domain.Economy.InventoryItem> InventoryItems { get; }
    DbSet<AwakenFit.Domain.Economy.UserLoadout> UserLoadouts { get; }
    DbSet<AwakenFit.Domain.Economy.ActiveEffect> ActiveEffects { get; }
    DbSet<AwakenFit.Domain.Economy.WalletTransaction> WalletTransactions { get; }
    DbSet<AwakenFit.Domain.Economy.ItemDelivery> ItemDeliveries { get; }
    DbSet<AwakenFit.Domain.Combat.UserCombat> UserCombats { get; }
    DbSet<AwakenFit.Domain.Combat.Battle> Battles { get; }
    DbSet<AwakenFit.Domain.Combat.CodexEntry> CodexEntries { get; }
    DbSet<AwakenFit.Domain.Combat.UserEvent> UserEvents { get; }
    DbSet<AwakenFit.Domain.Social.Friendship> Friendships { get; }
    DbSet<AwakenFit.Domain.Social.UserBlock> UserBlocks { get; }
    DbSet<AwakenFit.Domain.Social.Conversation> Conversations { get; }
    DbSet<AwakenFit.Domain.Social.ConversationMember> ConversationMembers { get; }
    DbSet<AwakenFit.Domain.Social.ChatMessage> ChatMessages { get; }
    DbSet<AwakenFit.Domain.Social.MessageReport> MessageReports { get; }
    DbSet<AwakenFit.Domain.Social.FeedEvent> FeedEvents { get; }
    DbSet<AwakenFit.Domain.Social.FeedReaction> FeedReactions { get; }
    DbSet<AwakenFit.Domain.Notifications.Notification> Notifications { get; }
    DbSet<AwakenFit.Domain.Notifications.PushSubscription> PushSubscriptions { get; }
    DbSet<UserGoal> UserGoals { get; }
    DbSet<RestDay> RestDays { get; }
    DbSet<SleepLog> SleepLogs { get; }
    DbSet<AwakenFit.Domain.Character.UserCharacter> UserCharacters { get; }
    // Stage 14 — account deletion (G8)
    DbSet<AwakenFit.Domain.Users.AccountDeletion> AccountDeletions { get; }
    // Stage 13 — admin and operations
    DbSet<AwakenFit.Domain.Operations.Announcement> Announcements { get; }
    DbSet<AwakenFit.Domain.Operations.BulkGrant> BulkGrants { get; }
    DbSet<AwakenFit.Domain.Operations.AdminJobReceipt> AdminJobReceipts { get; }
    DbSet<AwakenFit.Domain.Operations.UserSanction> UserSanctions { get; }
    DbSet<AwakenFit.Domain.Support.SupportTicket> SupportTickets { get; }
    DbSet<AwakenFit.Domain.Support.SupportMessage> SupportMessages { get; }
    // Stage 12 — seasons, season pass and events
    DbSet<AwakenFit.Domain.Seasons.Season> Seasons { get; }
    DbSet<AwakenFit.Domain.Seasons.SeasonEvent> SeasonEvents { get; }
    // Stage 11 — GPS routes (B1), body measurements and progress photos (F2)
    DbSet<AwakenFit.Domain.Workouts.WorkoutRoute> WorkoutRoutes { get; }
    DbSet<AwakenFit.Domain.Body.BodyMeasurement> BodyMeasurements { get; }
    DbSet<AwakenFit.Domain.Body.ProgressPhoto> ProgressPhotos { get; }
    // Stage 10 — competition
    DbSet<AwakenFit.Domain.Competition.Guild> Guilds { get; }
    DbSet<AwakenFit.Domain.Competition.GuildMember> GuildMembers { get; }
    DbSet<AwakenFit.Domain.Competition.GuildJoinRequest> GuildJoinRequests { get; }
    DbSet<AwakenFit.Domain.Competition.GuildRaid> GuildRaids { get; }
    DbSet<AwakenFit.Domain.Competition.RaidContribution> RaidContributions { get; }
    DbSet<AwakenFit.Domain.Competition.WorldBoss> WorldBosses { get; }
    DbSet<AwakenFit.Domain.Competition.WorldBossContribution> WorldBossContributions { get; }
    DbSet<AwakenFit.Domain.Competition.PvpProfile> PvpProfiles { get; }
    DbSet<AwakenFit.Domain.Competition.PvpMatch> PvpMatches { get; }
    DbSet<AwakenFit.Domain.Competition.Challenge> Challenges { get; }
    DbSet<AwakenFit.Domain.Competition.WorkoutTag> WorkoutTags { get; }
    DbSet<AwakenFit.Domain.Competition.League> Leagues { get; }
    DbSet<AwakenFit.Domain.Competition.UserAffiliation> UserAffiliations { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Forgets tracked, unsaved changes (used to retry after losing a race with a parallel request).</summary>
    void DiscardChanges();
}
