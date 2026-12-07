using AwakenFit.Application.Auditing;
using AwakenFit.Application.Catalog;
using AwakenFit.Application.Photos;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Templates;
using AwakenFit.Application.Workouts;
using AwakenFit.Application.Common;
using AwakenFit.Application.Diagnostics;
using AwakenFit.Application.FeatureFlags;
using AwakenFit.Application.Operations;
using AwakenFit.Application.Sessions;
using AwakenFit.Application.Versioning;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();
        services.AddScoped<IVersionService, VersionService>();
        services.AddScoped<IMaintenanceService, MaintenanceService>();
        services.AddScoped<IErrorLogService, ErrorLogService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<ISystemSettingsService, SystemSettingsService>();
        services.AddScoped<IUserSettingsService, UserSettingsService>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<IWorkoutService, WorkoutService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IPhotoService, PhotoService>();
        services.AddScoped<Progression.IProgressionService, Progression.ProgressionService>();
        services.AddScoped<Profiles.IProfileService, Profiles.ProfileService>();
        services.AddScoped<Motivation.IContentService, Motivation.ContentService>();
        services.AddScoped<Motivation.IMotivationEngine, Motivation.MotivationEngine>();
        services.AddScoped<Motivation.IMotivationService, Motivation.MotivationService>();
        services.AddScoped<IUiService, UiService>();
        services.AddScoped<Character.ICharacterService, Character.CharacterService>();
        services.AddScoped<Economy.IGearService, Economy.GearService>();
        services.AddScoped<Economy.IEconomyService, Economy.EconomyService>();
        services.AddScoped<Combat.ICombatBonusService, Combat.CombatBonusService>();
        services.AddScoped<Combat.ICombatService, Combat.CombatService>();

        // Stage 9 — social
        services.AddSingleton<Social.IPresenceTracker, Social.PresenceTracker>();
        services.AddScoped<Social.IProfanityService, Social.ProfanityService>();
        services.AddScoped<Social.IFriendGraph, Social.FriendGraph>();
        services.AddScoped<Social.ISocialService, Social.SocialService>();
        services.AddScoped<Social.IAdminSocialService, Social.AdminSocialService>();
        services.AddScoped<Chat.IChatService, Chat.ChatService>();
        services.AddScoped<Feed.IFeedPublisher, Feed.FeedPublisher>();
        services.AddScoped<Feed.IFeedService, Feed.FeedService>();
        services.AddScoped<Notifications.NotificationService>();
        services.AddScoped<Notifications.INotifier>(sp => sp.GetRequiredService<Notifications.NotificationService>());
        services.AddScoped<Notifications.INotificationService>(sp => sp.GetRequiredService<Notifications.NotificationService>());
        services.AddScoped<Notifications.INotificationJobs, Notifications.NotificationJobs>();

        // Stage 13 — announcements (P1), bulk grants, support tickets (P4)
        services.AddScoped<Admin.IAudienceResolver, Admin.AudienceResolver>();
        services.AddSingleton<Admin.AdminJobGate>();
        services.AddScoped<Admin.IAdminJobs, Admin.AdminJobs>();
        services.AddScoped<Admin.IAnnouncementService, Admin.AnnouncementService>();
        services.AddScoped<Admin.IAdminAnnouncementService, Admin.AdminAnnouncementService>();
        services.AddScoped<Admin.IAdminBulkGrantService, Admin.AdminBulkGrantService>();
        services.AddScoped<Support.SupportService>();
        services.AddScoped<Support.ISupportService>(sp => sp.GetRequiredService<Support.SupportService>());
        services.AddScoped<Support.IAdminSupportService>(sp => sp.GetRequiredService<Support.SupportService>());

        // Stage 12 — seasons, free season pass, events and prestige
        services.AddScoped<Seasons.ISeasonTracker, Seasons.SeasonTracker>();
        services.AddScoped<Seasons.ISeasonService, Seasons.SeasonService>();
        services.AddScoped<Seasons.IAdminSeasonService, Seasons.AdminSeasonService>();

        // Stage 11 — GPS, weather, camera (WorkoutExtras), voice commands, body measurements and progress photos
        services.AddScoped<Workouts.IWorkoutExtras, Workouts.WorkoutExtras>();
        services.AddScoped<Workouts.IVoiceService, Workouts.VoiceService>();
        services.AddScoped<Body.IBodyService, Body.BodyService>();

        // Stage 10 — competition
        services.AddScoped<Competition.ICompetitionTracker, Competition.CompetitionTracker>();
        services.AddScoped<Competition.IGuildService, Competition.GuildService>();
        services.AddScoped<Competition.ILeaderboardService, Competition.LeaderboardService>();
        services.AddScoped<Competition.IChallengeService, Competition.ChallengeService>();
        services.AddScoped<Competition.ITagService, Competition.TagService>();
        services.AddScoped<Competition.IWorldBossService, Competition.WorldBossService>();
        services.AddScoped<Competition.IAdminCompetitionService, Competition.AdminCompetitionService>();
        return services;
    }
}
