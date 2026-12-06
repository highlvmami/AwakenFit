using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Tests.Api;

public sealed class SocialApiTests : IClassFixture<AwakenFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AwakenFactory _factory;

    public SocialApiTests(AwakenFactory factory) => _factory = factory;

    private static async Task<JsonNode> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Xunit.Sdk.XunitException($"{(int)res.StatusCode}: {body}");
        return string.IsNullOrEmpty(body) ? new JsonObject() : JsonNode.Parse(body)!;
    }

    private static async Task<string> Code(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Code;

    private async Task<(HttpClient A, Guid AId, HttpClient B, Guid BId)> FriendsAsync(string a, string b)
    {
        var (ca, aa) = await _factory.RegisterAsync(a);
        var (cb, ab) = await _factory.RegisterAsync(b);
        await Read(await ca.PostAsJsonAsync("/api/social/friends/requests", new { userName = b }));
        var incoming = (await Read(await cb.GetAsync("/api/social/friends")))["incoming"]!.AsArray();
        await Read(await cb.PostAsync($"/api/social/friends/requests/{incoming[0]!["id"]}/accept", null));
        return (ca, aa.User.Id, cb, ab.User.Id);
    }

    [Fact]
    public async Task Friend_requests_can_be_sent_accepted_removed_and_blocked()
    {
        var (a, aAuth) = await _factory.RegisterAsync("so_alpha");
        var (b, bAuth) = await _factory.RegisterAsync("so_bravo");

        var found = await Read(await a.GetAsync("/api/social/search?q=so_br"));
        Assert.Contains(found.AsArray(), u => u!["userName"]!.GetValue<string>() == "so_bravo");
        Assert.Empty((await Read(await a.GetAsync("/api/social/search?q=s"))).AsArray());

        var sent = await Read(await a.PostAsJsonAsync("/api/social/friends/requests", new { userName = "so_bravo" }));
        Assert.Single(sent["outgoing"]!.AsArray());
        Assert.Equal("FRIEND_PENDING", await Code(await a.PostAsJsonAsync("/api/social/friends/requests", new { userName = "so_bravo" })));
        Assert.Equal("FRIEND_SELF", await Code(await a.PostAsJsonAsync("/api/social/friends/requests", new { userName = "so_alpha" })));

        // B got a notification and sees the request.
        var notes = await Read(await b.GetAsync("/api/notifications"));
        Assert.Contains(notes["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "friend-request");
        var friendsB = await Read(await b.GetAsync("/api/social/friends"));
        var requestId = friendsB["incoming"]![0]!["id"]!.GetValue<Guid>();

        // A "friends only" profile hides its details from a stranger.
        var hidden = await Read(await b.GetAsync("/api/social/users/so_alpha"));
        Assert.False(hidden["visible"]!.GetValue<bool>());
        Assert.Equal("incoming", hidden["user"]!["relation"]!.GetValue<string>());

        friendsB = await Read(await b.PostAsync($"/api/social/friends/requests/{requestId}/accept", null));
        Assert.Equal("so_alpha", friendsB["friends"]![0]!["user"]!["userName"]!.GetValue<string>());
        var profile = await Read(await b.GetAsync("/api/social/users/so_alpha"));
        Assert.True(profile["visible"]!.GetValue<bool>());
        Assert.True(profile["canMessage"]!.GetValue<bool>());
        Assert.Equal(9, profile["stats"]!.AsArray().Count);

        // L1 — comparison.
        var cmp = await Read(await a.GetAsync("/api/social/users/so_bravo/compare"));
        Assert.Equal("so_alpha", cmp["me"]!["user"]!["userName"]!.GetValue<string>());
        Assert.Equal("so_bravo", cmp["them"]!["user"]!["userName"]!.GetValue<string>());
        Assert.NotEmpty(cmp["them"]!["derived"]!.AsArray());

        // Unfriend, then block: the blocked user can no longer find or add the blocker.
        await Read(await a.DeleteAsync($"/api/social/friends/{bAuth.User.Id}"));
        Assert.Empty((await Read(await a.GetAsync("/api/social/friends")))["friends"]!.AsArray());
        await Read(await a.PostAsync($"/api/social/blocks/{bAuth.User.Id}", null));
        Assert.Empty((await Read(await b.GetAsync("/api/social/search?q=so_al"))).AsArray());
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync("/api/social/friends/requests", new { userName = "so_alpha" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/api/social/users/so_alpha")).StatusCode);
        Assert.Equal("FRIEND_BLOCKED_BY_YOU", await Code(await a.PostAsJsonAsync("/api/social/friends/requests", new { userName = "so_bravo" })));
        await Read(await a.DeleteAsync($"/api/social/blocks/{bAuth.User.Id}"));
        await Read(await b.PostAsJsonAsync("/api/social/friends/requests", new { userName = "so_alpha" }));
        // A request back from the other side accepts it.
        var mutual = await Read(await a.PostAsJsonAsync("/api/social/friends/requests", new { userId = bAuth.User.Id }));
        Assert.Single(mutual["friends"]!.AsArray());
        Assert.Equal(aAuth.User.Id, (await Read(await b.GetAsync("/api/social/friends")))["friends"]![0]!["user"]!["id"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Chat_messages_are_encrypted_at_rest_masked_reportable_and_moderator_views_are_audited()
    {
        var (a, aId, b, bId) = await FriendsAsync("so_chat_a", "so_chat_b");
        var conv = await Read(await a.PostAsJsonAsync("/api/chat/conversations", new { userName = "so_chat_b" }));
        var convId = conv["id"]!.GetValue<Guid>();
        Assert.True(conv["canSend"]!.GetValue<bool>());

        var msg = await Read(await a.PostAsJsonAsync($"/api/chat/conversations/{convId}/messages", new { text = "Selam salak, yarın koşu var mı?" }));
        Assert.Equal("Selam *****, yarın koşu var mı?", msg["text"]!.GetValue<string>());
        Assert.Equal("CHAT_EMPTY", await Code(await a.PostAsJsonAsync($"/api/chat/conversations/{convId}/messages", new { text = "  " })));

        // The database holds ciphertext only.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.ChatMessages.AsNoTracking().SingleAsync(m => m.ConversationId == convId);
            Assert.DoesNotContain("koşu", System.Text.Encoding.UTF8.GetString(row.Cipher));
            Assert.Equal(12, row.Nonce.Length);
            Assert.Equal(16, row.Tag.Length);
        }

        // B sees one unread conversation and the message; reading clears it.
        var list = await Read(await b.GetAsync("/api/chat/conversations"));
        Assert.Equal(1, list[0]!["unread"]!.GetValue<int>());
        var page = await Read(await b.GetAsync($"/api/chat/conversations/{convId}/messages"));
        Assert.Equal("Selam *****, yarın koşu var mı?", page["items"]![0]!["text"]!.GetValue<string>());
        await Read(await b.PostAsync($"/api/chat/conversations/{convId}/read", null));
        Assert.Equal(0, (await Read(await b.GetAsync("/api/chat/conversations")))[0]!["unread"]!.GetValue<int>());
        Assert.NotNull((await Read(await a.GetAsync($"/api/chat/conversations/{convId}/messages")))["otherReadAt"]);

        // Report → moderation queue → audited view → resolve with removal.
        var messageId = msg["id"]!.GetValue<Guid>();
        Assert.Equal("REPORT_SELF", await Code(await a.PostAsJsonAsync($"/api/chat/messages/{messageId}/report", new { reason = "harassment" })));
        await Read(await b.PostAsJsonAsync($"/api/chat/messages/{messageId}/report", new { reason = "harassment", note = "rude" }));
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var reports = await Read(await admin.GetAsync("/api/admin/moderation/reports?status=Open"));
        var report = reports.AsArray().First(r => r!["messageId"]!.GetValue<Guid>() == messageId)!;
        Assert.Equal("so_chat_a", report["reportedUser"]!.GetValue<string>());

        var view = await Read(await admin.GetAsync($"/api/admin/moderation/conversations/{convId}?reason=report"));
        Assert.True(view["messages"]![0]!["reported"]!.GetValue<bool>());
        Assert.Contains("koşu", view["messages"]![0]!["text"]!.GetValue<string>());
        var audit = await Read(await admin.GetAsync("/api/admin/audit-logs?action=moderation.chat-viewed"));
        Assert.Contains(audit["items"]!.AsArray(), e => e!["entityId"]!.GetValue<string>() == convId.ToString());

        await Read(await admin.PostAsJsonAsync($"/api/admin/moderation/reports/{report["id"]}/resolve",
            new { status = "Actioned", resolution = "warned", removeMessage = true }));
        var after = await Read(await b.GetAsync($"/api/chat/conversations/{convId}/messages"));
        Assert.True(after["items"]![0]!["removed"]!.GetValue<bool>());
        Assert.Null(after["items"]![0]!["text"]);

        // Only friends can chat.
        await Read(await a.DeleteAsync($"/api/social/friends/{bId}"));
        Assert.Equal("CHAT_NOT_FRIENDS", await Code(await a.PostAsJsonAsync($"/api/chat/conversations/{convId}/messages", new { text = "hey" })));
        var (stranger, _) = await _factory.RegisterAsync("so_chat_x");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/chat/conversations/{convId}")).StatusCode);
        _ = aId;
    }

    private static async Task RunAsync(HttpClient c, string clientId)
    {
        var sports = await Read(await c.GetAsync("/api/sports"));
        var run = sports.AsArray().First(s => s!["key"]!.GetValue<string>() == "running")!["id"]!.GetValue<Guid>();
        await Read(await c.PostAsJsonAsync("/api/workouts", new
        {
            clientId, sportId = run, startedAt = DateTimeOffset.UtcNow.AddMinutes(-40), durationSeconds = 30 * 60, intensity = "Moderate",
            distanceMeters = 5000,
        }));
    }

    [Fact]
    public async Task Friends_see_shared_workouts_in_the_feed_and_can_react()
    {
        var (a, _, b, _) = await FriendsAsync("so_feed_a", "so_feed_b");
        await RunAsync(a, "so-feed-run-1");

        var feed = await Read(await b.GetAsync("/api/feed"));
        var item = feed["items"]!.AsArray().First(i => i!["kind"]!.GetValue<string>() == "workout")!;
        Assert.Equal("so_feed_a", item["user"]!["userName"]!.GetValue<string>());
        Assert.Equal("5", item["data"]!["km"]!.GetValue<string>());
        Assert.Contains("congrats", feed["reactions"]!.AsArray().Select(r => r!.GetValue<string>()));

        var reacted = await Read(await b.PutAsJsonAsync($"/api/feed/{item["id"]}/reaction", new { reaction = "fire" }));
        Assert.Equal(1, reacted["reactions"]!["fire"]!.GetValue<int>());
        Assert.Equal("fire", reacted["myReaction"]!.GetValue<string>());
        Assert.Equal("FEED_REACTION", await Code(await b.PutAsJsonAsync($"/api/feed/{item["id"]}/reaction", new { reaction = "nope" })));
        var notes = await Read(await a.GetAsync("/api/notifications"));
        Assert.Contains(notes["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "reaction");

        // Turning workout sharing off hides the item from friends (also the old ones), not from the owner.
        await Read(await a.PutAsJsonAsync("/api/social/privacy", new { showOnline = true, sharing = new { workouts = false } }));
        Assert.DoesNotContain((await Read(await b.GetAsync("/api/feed")))["items"]!.AsArray(), i => i!["kind"]!.GetValue<string>() == "workout");
        Assert.Contains((await Read(await a.GetAsync("/api/feed")))["items"]!.AsArray(), i => i!["kind"]!.GetValue<string>() == "workout");
    }

    [Fact]
    public async Task An_invite_code_links_the_new_user_and_pays_both_sides_at_the_target_level()
    {
        var (inviter, _) = await _factory.RegisterAsync("so_inviter");
        var invite = await Read(await inviter.GetAsync("/api/social/invite"));
        var code = invite["code"]!.GetValue<string>();
        Assert.Equal(8, code.Length);
        Assert.Equal("so_inviter", (await Read(await _factory.CreateClient().GetAsync($"/api/invites/{code.ToLowerInvariant()}")))["userName"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.NotFound, (await _factory.CreateClient().GetAsync("/api/invites/ZZZZZZZZ")).StatusCode);

        var anon = _factory.CreateClient();
        var bad = await anon.PostAsJsonAsync("/api/auth/register", new { email = "so_inv_bad@example.com", userName = "so_inv_bad", password = "Hunter123", acceptPrivacy = true, inviteCode = "ZZZZZZZZ" });
        Assert.Equal("INVITE_INVALID", await Code(bad));
        var offensive = await anon.PostAsJsonAsync("/api/auth/register", new { email = "so_x@example.com", userName = "xx_salak_xx", password = "Hunter123", acceptPrivacy = true });
        Assert.Equal("USERNAME_OFFENSIVE", await Code(offensive));

        var reg = await anon.PostAsJsonAsync("/api/auth/register", new { email = "so_invitee@example.com", userName = "so_invitee", password = "Hunter123", acceptPrivacy = true, inviteCode = code });
        var auth = (await reg.Content.ReadFromJsonAsync<AuthBody>(Json))!;
        invite = await Read(await inviter.GetAsync("/api/social/invite"));
        Assert.False(invite["invited"]![0]!["rewarded"]!.GetValue<bool>());

        // An admin lifts the invitee to the reward level; the next settlement pays both.
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var goldBefore = (await Read(await inviter.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>();
        await Read(await admin.PutAsJsonAsync($"/api/admin/users/{auth.User.Id}/progress", new { totalXp = 200000, reason = "test" }));
        invite = await Read(await inviter.GetAsync("/api/social/invite"));
        Assert.True(invite["invited"]![0]!["rewarded"]!.GetValue<bool>());
        Assert.Equal(1, invite["rewardedCount"]!.GetValue<int>());
        Assert.True((await Read(await inviter.GetAsync("/api/me/progress")))["gold"]!.GetValue<long>() > goldBefore);
    }

    [Fact]
    public async Task Notification_preferences_mute_types_and_quiet_hours_delay_the_push()
    {
        var (a, _, b, bId) = await FriendsAsync("so_note_a", "so_note_b");
        var prefs = await Read(await b.GetAsync("/api/notifications/preferences"));
        Assert.Contains("message", prefs["types"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Equal("Smart", prefs["preferences"]!["reminder"]!.GetValue<string>());

        await Read(await b.PutAsJsonAsync("/api/notifications/preferences", new { muted = new[] { "message" }, quietHours = true, quietFrom = 0, quietUntil = 0, reminder = "Fixed", reminderHour = 7, push = true }));
        var conv = await Read(await a.PostAsJsonAsync("/api/chat/conversations", new { userId = bId }));
        await Read(await a.PostAsJsonAsync($"/api/chat/conversations/{conv["id"]}/messages", new { text = "hey" }));
        var notes = await Read(await b.GetAsync("/api/notifications"));
        Assert.DoesNotContain(notes["items"]!.AsArray(), n => n!["type"]!.GetValue<string>() == "message");

        // Bad values are refused.
        Assert.Equal("NOTIFY_INVALID", await Code(await b.PutAsJsonAsync("/api/notifications/preferences", new { muted = new[] { "nope" } })));

        var unread = await Read(await b.GetAsync("/api/notifications/unread"));
        await Read(await b.PostAsJsonAsync("/api/notifications/read", new { ids = (object?)null }));
        Assert.Equal(0, (await Read(await b.GetAsync("/api/notifications/unread")))["count"]!.GetValue<int>());
        Assert.True(unread["count"]!.GetValue<int>() >= 1);

        // The phone app gets its local reminder schedule.
        var schedule = await Read(await b.GetAsync("/api/notifications/local-schedule"));
        Assert.Contains(schedule.AsArray(), i => i!["type"]!.GetValue<string>() == "reminder");

        // Admin test notification and settings.
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var sent = await Read(await admin.PostAsJsonAsync("/api/admin/social/notifications/test", new { userId = bId, title = "Deneme", body = "Merhaba" }));
        Assert.True(sent["sent"]!.GetValue<bool>());
        var latest = (await Read(await b.GetAsync("/api/notifications")))["items"]![0]!;
        Assert.Equal("[SİSTEM] Deneme", latest["title"]!.GetValue<string>());
        var adminNotes = await Read(await admin.GetAsync("/api/admin/social/notifications"));
        Assert.True(adminNotes["pushConfigured"]!.GetValue<bool>());
        Assert.Contains(adminNotes["texts"]!.AsArray(), t => t!["type"]!.GetValue<string>() == "streak-danger" && t["lang"]!.GetValue<string>() == "en");
    }

    [Fact]
    public async Task Admin_edits_the_word_list_and_social_settings()
    {
        var (admin, _) = await _factory.SignInAsync(AwakenFactory.AdminLogin, AwakenFactory.AdminPassword);
        var list = await Read(await admin.GetAsync("/api/admin/moderation/profanity"));
        var words = list["words"]!.AsArray().Select(w => w!.GetValue<string>()).Append("kötükelime").ToList();
        await Read(await admin.PutAsJsonAsync("/api/admin/moderation/profanity", new { enabled = true, words }));
        var test = await Read(await admin.PostAsJsonAsync("/api/admin/moderation/profanity/test", new { text = "bu bir KÖTÜKELİME" }));
        Assert.Equal("bu bir **********", test["masked"]!.GetValue<string>());

        var s = await Read(await admin.GetAsync("/api/admin/social/settings"));
        s["inviteRewardLevel"] = 7;
        await Read(await admin.PutAsJsonAsync("/api/admin/social/settings", s));
        Assert.Equal(7, (await Read(await admin.GetAsync("/api/admin/social/settings")))["inviteRewardLevel"]!.GetValue<int>());
        s["maxFriends"] = 0;
        Assert.Equal("SOCIAL_INVALID", await Code(await admin.PutAsJsonAsync("/api/admin/social/settings", s)));

        var dash = await Read(await admin.GetAsync("/api/admin/social/dashboard"));
        Assert.True(dash["users"]!.GetValue<int>() >= 1);

        var (user, _) = await _factory.RegisterAsync("so_plain");
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/moderation/reports")).StatusCode);
    }

    [Fact]
    public async Task Scheduled_jobs_run_for_every_user_without_failing_and_never_repeat_a_notice()
    {
        var (u, _) = await _factory.RegisterAsync("so_sched");
        await RunAsync(u, "so-sched-run");
        using var scope = _factory.Services.CreateScope();
        var jobs = scope.ServiceProvider.GetRequiredService<AwakenFit.Application.Notifications.INotificationJobs>();
        await jobs.RunScheduledAsync();
        var first = (await Read(await u.GetAsync("/api/notifications")))["items"]!.AsArray().Count;
        await jobs.RunScheduledAsync();
        Assert.Equal(first, (await Read(await u.GetAsync("/api/notifications")))["items"]!.AsArray().Count);
        Assert.True(await jobs.DispatchPushAsync() >= 0);
    }
}
