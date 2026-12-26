namespace AwakenFit.Domain.Auditing;

public static class AuditActions
{
    public const string UserRolesChanged = "user.roles.changed";
    public const string FeatureFlagCreated = "feature-flag.created";
    public const string FeatureFlagUpdated = "feature-flag.updated";
    public const string FeatureFlagDeleted = "feature-flag.deleted";
    public const string VersionUpdated = "version.updated";
    public const string MaintenanceChanged = "maintenance.changed";
    public const string SessionRevokedByAdmin = "session.revoked-by-admin";

    public const string SportCreated = "sport.created";
    public const string SportUpdated = "sport.updated";
    public const string ExerciseCreated = "exercise.created";
    public const string ExerciseUpdated = "exercise.updated";
    public const string TemplateCreated = "template.created";
    public const string TemplateUpdated = "template.updated";
    public const string TemplateDeleted = "template.deleted";
    public const string SettingsUpdated = "settings.updated";
    public const string WorkoutApproved = "workout.review.approved";
    public const string WorkoutRejected = "workout.review.rejected";
    public const string ProgressAdjusted = "progress.adjusted";
    public const string ProgressReset = "progress.reset";
    public const string TemporaryPasswordIssued = "user.temporary-password";
    public const string GameBalanceUpdated = "game-balance.updated";
    public const string ContentCreated = "content.created";
    public const string ContentUpdated = "content.updated";
    public const string ContentDeleted = "content.deleted";
    public const string MotivationAdjusted = "motivation.adjusted";
    public const string OnboardingReset = "user.onboarding-reset";
    public const string CharacterReset = "user.character-reset";
    public const string ItemGranted = "economy.item-granted";
    public const string ItemRemoved = "economy.item-removed";
    public const string WalletAdjusted = "economy.wallet-adjusted";
    public const string EconomyUpdated = "economy.balance-updated";
    public const string CombatUpdated = "combat.balance-updated";
    public const string CombatAdjusted = "combat.user-adjusted";
    public const string ChatViewed = "moderation.chat-viewed";
    /// <summary>B1 — staff opened the GPS route of a workout in the review queue.</summary>
    public const string RouteViewed = "moderation.route-viewed";
    public const string MessageRemoved = "moderation.message-removed";
    public const string ReportResolved = "moderation.report-resolved";
    public const string ProfanityUpdated = "moderation.profanity-updated";
    public const string SocialUpdated = "social.settings-updated";
    public const string NotificationsUpdated = "notifications.settings-updated";
    public const string NotificationSent = "notifications.sent";
    public const string GuildAdminUpdated = "competition.guild-updated";
    public const string GuildAdminDisbanded = "competition.guild-disbanded";
    public const string WorldBossCreated = "competition.world-boss-created";
    public const string WorldBossCancelled = "competition.world-boss-cancelled";
    public const string LeagueSaved = "competition.league-saved";
    public const string PvpAdjusted = "competition.pvp-adjusted";
    public const string SeasonCreated = "seasons.season-created";
    public const string SeasonUpdated = "seasons.season-updated";
    public const string SeasonDeleted = "seasons.season-deleted";
    public const string EventCreated = "seasons.event-created";
    public const string EventUpdated = "seasons.event-updated";
    public const string EventDeleted = "seasons.event-deleted";
    // Stage 13 — admin and operations
    public const string AnnouncementCreated = "announcements.created";
    public const string AnnouncementUpdated = "announcements.updated";
    public const string AnnouncementCancelled = "announcements.cancelled";
    public const string BulkGrantCreated = "bulk-grants.created";
    public const string BulkGrantCancelled = "bulk-grants.cancelled";
    public const string UserSanctioned = "user.sanctioned";
    public const string UserSanctionLifted = "user.sanction-lifted";
    public const string UserViewedAs = "user.viewed-as";
    public const string TicketReplied = "support.replied";
    public const string TicketStatusChanged = "support.status-changed";
    // Stage 14 — accounts and privacy
    public const string GoogleLinked = "account.google-linked";
    public const string GoogleUnlinked = "account.google-unlinked";
    public const string PasswordSet = "account.password-set";
    public const string UserNameChosen = "account.username-chosen";
    public const string DataExported = "account.data-exported";
    public const string DeletionRequested = "account.deletion-requested";
    public const string DeletionCancelled = "account.deletion-cancelled";
    public const string AccountDeleted = "account.deleted";
    public const string DemoReset = "demo.reset";
}
