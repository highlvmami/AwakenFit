using AwakenFit.Api.Controllers.Admin;
using AwakenFit.Application.Chat;
using AwakenFit.Application.Feed;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Social;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 9 — friends (D1), profile links, comparison (L1), invites (L7) and privacy.</summary>
[Route("api/social")]
public sealed class SocialController(ISocialService social) : UserControllerBase
{
    /// <summary>Users whose name starts with the query (at least 2 characters).</summary>
    [HttpGet("search")]
    public Task<IReadOnlyList<UserCardDto>> Search([FromQuery] string q, CancellationToken ct) => social.SearchAsync(q, ct);

    /// <summary>Friends (online first), incoming and outgoing requests, and blocked users.</summary>
    [HttpGet("friends")]
    public Task<FriendsDto> Friends(CancellationToken ct) => social.GetFriendsAsync(ct);

    /// <summary>Sends a friend request by user name or id. If they already asked you, this accepts it.</summary>
    [HttpPost("friends/requests")]
    public Task<FriendsDto> Request(FriendRequestBody body, CancellationToken ct) => social.RequestAsync(body, ct);

    [HttpPost("friends/requests/{id:guid}/accept")]
    public Task<FriendsDto> Accept(Guid id, CancellationToken ct) => social.AcceptAsync(id, ct);

    /// <summary>Declines, cancels or unfriends, whichever applies to that user.</summary>
    [HttpDelete("friends/{userId:guid}")]
    public Task<FriendsDto> Remove(Guid userId, CancellationToken ct) => social.RemoveAsync(userId, ct);

    [HttpPost("blocks/{userId:guid}")]
    public Task<FriendsDto> Block(Guid userId, CancellationToken ct) => social.BlockAsync(userId, ct);

    [HttpDelete("blocks/{userId:guid}")]
    public Task<FriendsDto> Unblock(Guid userId, CancellationToken ct) => social.UnblockAsync(userId, ct);

    /// <summary>Profile behind /u/{userName}; hidden parts depend on the owner's privacy setting.</summary>
    [HttpGet("users/{userName}")]
    public Task<PublicProfileDto> Profile(string userName, CancellationToken ct) => social.GetProfileAsync(userName, ct);

    /// <summary>L1 — "who is stronger?": both profiles side by side.</summary>
    [HttpGet("users/{userName}/compare")]
    public Task<CompareDto> Compare(string userName, CancellationToken ct) => social.CompareAsync(userName, ct);

    /// <summary>L7 — your invite code and the people who joined with it.</summary>
    [HttpGet("invite")]
    public Task<InviteDto> Invite(CancellationToken ct) => social.GetInviteAsync(ct);

    [HttpGet("privacy")]
    public Task<PrivacyDto> Privacy(CancellationToken ct) => social.GetPrivacyAsync(ct);

    [HttpPut("privacy")]
    public Task<PrivacyDto> SavePrivacy(PrivacyUpdate request, CancellationToken ct) => social.UpdatePrivacyAsync(request, ct);
}

/// <summary>L7 — the register page checks an invite link before sign-up.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/invites")]
public sealed class InvitesController(ISocialService social) : ControllerBase
{
    [HttpGet("{code}")]
    public async Task<ActionResult<InviteLookupDto>> Lookup(string code, CancellationToken ct) =>
        await social.LookupInviteAsync(code, ct) is { } found ? found : NotFound();
}

/// <summary>Private chat between friends. Messages are stored encrypted; moderators can read them (audited).</summary>
[Route("api/chat")]
public sealed class ChatController(IChatService chat) : UserControllerBase
{
    [HttpGet("info")]
    public Task<ChatInfoDto> Info(CancellationToken ct) => chat.InfoAsync(ct);

    [HttpGet("conversations")]
    public Task<IReadOnlyList<ConversationDto>> List(CancellationToken ct) => chat.ListAsync(ct);

    /// <summary>Opens (or creates) the conversation with a friend.</summary>
    [HttpPost("conversations")]
    public Task<ConversationDto> Open(OpenConversationRequest request, CancellationToken ct) => chat.OpenAsync(request, ct);

    [HttpGet("conversations/{id:guid}")]
    public Task<ConversationDto> Get(Guid id, CancellationToken ct) => chat.GetAsync(id, ct);

    /// <summary>Newest page first; pass <c>before</c> (the oldest loaded time) for older messages.</summary>
    [HttpGet("conversations/{id:guid}/messages")]
    public Task<MessagePageDto> Messages(Guid id, [FromQuery] DateTimeOffset? before, CancellationToken ct) => chat.MessagesAsync(id, before, ct);

    [HttpPost("conversations/{id:guid}/messages")]
    public Task<MessageDto> Send(Guid id, SendMessageRequest request, CancellationToken ct) => chat.SendAsync(id, request.Text, ct);

    [HttpPost("conversations/{id:guid}/read")]
    public Task Read(Guid id, CancellationToken ct) => chat.MarkReadAsync(id, ct);

    [HttpPost("messages/{id:guid}/report")]
    public Task Report(Guid id, ReportMessageRequest request, CancellationToken ct) => chat.ReportAsync(id, request, ct);
}

/// <summary>D6 — activity feed.</summary>
[Route("api/feed")]
public sealed class FeedController(IFeedService feed) : UserControllerBase
{
    /// <summary>Your and your friends' items; with <c>user</c> only that person's items.</summary>
    [HttpGet]
    public Task<FeedPageDto> Get([FromQuery] DateTimeOffset? before, [FromQuery] string? user, CancellationToken ct) => feed.GetAsync(before, user, ct);

    /// <summary>Sets your reaction (null removes it).</summary>
    [HttpPut("{id:guid}/reaction")]
    public Task<FeedItemDto> React(Guid id, ReactRequest request, CancellationToken ct) => feed.ReactAsync(id, request, ct);

    /// <summary>Shares (or hides) the workout photo of one of your items.</summary>
    [HttpPut("{id:guid}/photo")]
    public Task<FeedItemDto> SharePhoto(Guid id, SharePhotoRequest request, CancellationToken ct) => feed.SharePhotoAsync(id, request, ct);
}

/// <summary>G2 — in-app notifications, preferences (N1, N2) and Web Push subscriptions.</summary>
[Route("api/notifications")]
public sealed class NotificationsController(INotificationService notifications) : UserControllerBase
{
    [HttpGet]
    public Task<NotificationListDto> List([FromQuery] int page, CancellationToken ct) => notifications.ListAsync(page, ct);

    [HttpGet("unread")]
    public async Task<object> Unread(CancellationToken ct) => new { count = await notifications.UnreadAsync(ct) };

    /// <summary>Marks the given ids (or all) as read.</summary>
    [HttpPost("read")]
    public Task Read(MarkReadRequest request, CancellationToken ct) => notifications.MarkReadAsync(request, ct);

    [HttpGet("preferences")]
    public Task<NotificationPrefsDto> Prefs(CancellationToken ct) => notifications.GetPrefsAsync(ct);

    [HttpPut("preferences")]
    public Task<NotificationPrefsDto> SavePrefs(NotificationPreferences prefs, CancellationToken ct) => notifications.UpdatePrefsAsync(prefs, ct);

    [HttpPost("push")]
    public Task Subscribe(PushSubscribeRequest request, CancellationToken ct) => notifications.SubscribeAsync(request, ct);

    [HttpDelete("push")]
    public Task Unsubscribe([FromQuery] string endpoint, CancellationToken ct) => notifications.UnsubscribeAsync(endpoint, ct);

    /// <summary>For the phone app: reminders it should schedule as local notifications.</summary>
    [HttpGet("local-schedule")]
    public Task<IReadOnlyList<LocalScheduleItem>> LocalSchedule(CancellationToken ct) => notifications.LocalScheduleAsync(ct);
}

/// <summary>Moderation: the report queue and audited conversation viewing. Moderators and admins.</summary>
[Route("api/admin/moderation")]
public sealed class AdminModerationController(IAdminSocialService admin) : AdminControllerBase
{
    [HttpGet("reports")]
    public Task<IReadOnlyList<ReportDto>> Reports([FromQuery] ReportStatus? status, CancellationToken ct) => admin.ReportsAsync(status, ct);

    [HttpPost("reports/{id:guid}/resolve")]
    public Task<ReportDto> Resolve(Guid id, ResolveReportRequest request, CancellationToken ct) => admin.ResolveAsync(id, request, ct);

    /// <summary>Decrypted messages of a conversation. Every call is written to the audit log.</summary>
    [HttpGet("conversations/{id:guid}")]
    public Task<ModerationConversationDto> Conversation(Guid id, [FromQuery] DateTimeOffset? before, [FromQuery] string? reason, CancellationToken ct) =>
        admin.ConversationAsync(id, before, reason ?? "", ct);

    /// <summary>A user's conversations (no message text).</summary>
    [HttpGet("users/{userId:guid}/conversations")]
    public Task<IReadOnlyList<AdminConversationSummaryDto>> UserConversations(Guid userId, CancellationToken ct) => admin.UserConversationsAsync(userId, ct);

    [HttpDelete("messages/{id:guid}")]
    public Task RemoveMessage(Guid id, CancellationToken ct) => admin.RemoveMessageAsync(id, ct);

    /// <summary>O7 — the word list. Moderators can edit it.</summary>
    [HttpGet("profanity")]
    public Task<ProfanitySettings> Profanity(CancellationToken ct) => admin.GetProfanityAsync(ct);

    [HttpPut("profanity")]
    public Task<ProfanitySettings> SaveProfanity(ProfanitySettings value, CancellationToken ct) => admin.SaveProfanityAsync(value, ct);

    [HttpPost("profanity/test")]
    public Task<ProfanityTestDto> TestProfanity(ProfanityTestRequest request, CancellationToken ct) => admin.TestProfanityAsync(request.Text, ct);
}

/// <summary>Stage 9 admin: social numbers and settings, notification timing and texts. Changes are audited.</summary>
[Authorize(Roles = Roles.Admin)]
[Route("api/admin/social")]
public sealed class AdminSocialController(IAdminSocialService admin) : AdminControllerBase
{
    [HttpGet("dashboard")]
    public Task<SocialDashboardDto> Dashboard(CancellationToken ct) => admin.DashboardAsync(ct);

    [HttpGet("settings")]
    public Task<SocialSettings> Settings(CancellationToken ct) => admin.GetSettingsAsync(ct);

    [HttpPut("settings")]
    public Task<SocialSettings> SaveSettings(SocialSettings value, CancellationToken ct) => admin.SaveSettingsAsync(value, ct);

    [HttpGet("settings/defaults")]
    public SocialSettings Defaults() => new();

    [HttpGet("notifications")]
    public Task<AdminNotificationsDto> Notifications(CancellationToken ct) => admin.GetNotificationsAsync(ct);

    [HttpPut("notifications")]
    public Task<AdminNotificationsDto> SaveNotifications(NotificationSettings value, CancellationToken ct) => admin.SaveNotificationsAsync(value, ct);

    /// <summary>Sends a "[SYSTEM]" notification to one user (to check push on a device).</summary>
    [HttpPost("notifications/test")]
    public async Task<object> Test(AdminTestNotification request, CancellationToken ct) => new { sent = await admin.SendTestAsync(request, ct) };
}
