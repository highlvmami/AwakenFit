using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AwakenFit.Application.Common;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Api.Hubs;

/// <summary>SignalR identifies users by the JWT "sub" claim (inbound claim mapping is off).</summary>
public sealed class SubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        connection.User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? connection.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
}

/// <summary>
/// The one realtime channel of the app (spec §1, SignalR): chat messages, read receipts, typing, notifications and presence (L8).
/// Clients only listen and send small signals here; everything that changes data goes through the REST API.
/// </summary>
[Authorize]
public sealed class AppHub(IPresenceTracker presence, IAppDbContext db, IClock clock, IFriendGraph friends) : Hub
{
    private Guid UserId => Guid.Parse(Context.UserIdentifier!);

    public override async Task OnConnectedAsync()
    {
        if (presence.Connected(UserId, Context.ConnectionId)) await AnnounceAsync(PresenceStatus.Online);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (presence.Disconnected(UserId, Context.ConnectionId))
        {
            var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == UserId);
            if (profile is null)
            {
                profile = UserProfile.Create(UserId, clock.UtcNow);
                db.UserProfiles.Add(profile);
            }
            profile.Seen(clock.UtcNow);
            await db.SaveChangesAsync();
            await AnnounceAsync(PresenceStatus.Offline);
        }
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>L8 — "training now" while the workout logger is open.</summary>
    public async Task SetTraining(bool training)
    {
        if (presence.SetTraining(UserId, training)) await AnnounceAsync(training ? PresenceStatus.Training : PresenceStatus.Online);
    }

    /// <summary>"Typing…" for the other members of a conversation the caller belongs to.</summary>
    public async Task Typing(Guid conversationId)
    {
        var members = await db.ConversationMembers.AsNoTracking().Where(m => m.ConversationId == conversationId).Select(m => m.UserId).ToListAsync();
        if (!members.Contains(UserId)) return;
        await Clients.Users(members.Where(m => m != UserId).Select(m => m.ToString()).ToList())
            .SendAsync(RealtimeEvents.Typing, new { conversationId, userId = UserId });
    }

    private async Task AnnounceAsync(PresenceStatus status)
    {
        var show = await db.UserProfiles.AsNoTracking().Where(p => p.UserId == UserId).Select(p => (bool?)p.ShowOnline).FirstOrDefaultAsync() ?? true;
        if (!show) return;
        var ids = await friends.FriendIdsAsync(UserId);
        if (ids.Count == 0) return;
        await Clients.Users(ids.Select(i => i.ToString()).ToList())
            .SendAsync(RealtimeEvents.Presence, new { userId = UserId, status, lastSeen = status == PresenceStatus.Offline ? clock.UtcNow : (DateTimeOffset?)null });
    }
}

public sealed class SignalRRealtime(IHubContext<AppHub> hub) : IRealtime
{
    public Task ToUserAsync(Guid userId, string eventName, object payload, CancellationToken ct = default) =>
        hub.Clients.User(userId.ToString()).SendAsync(eventName, payload, ct);

    public Task ToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken ct = default) =>
        hub.Clients.Users(userIds.Distinct().Select(u => u.ToString()).ToList()).SendAsync(eventName, payload, ct);

    public Task ToAllAsync(string eventName, object payload, CancellationToken ct = default) => hub.Clients.All.SendAsync(eventName, payload, ct);
}
