using AwakenFit.Application.Notifications;
using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Support;

namespace AwakenFit.Tests.Domain;

/// <summary>Stage 13 — audiences, job life cycle, bulk grant and sanction rules, support tickets.</summary>
public sealed class AdminOpsDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Admin = Guid.NewGuid();

    private static AudienceFacts Facts(int level = 5, Guid? school = null, Guid? city = null, string lang = "tr", DateTimeOffset? seen = null,
        Guid? id = null) => new(id ?? Guid.NewGuid(), level, school, city, lang, seen, Now);

    [Fact]
    public void Empty_audience_is_everyone()
    {
        var a = new Audience();
        Assert.True(a.IsEveryone);
        Assert.True(a.Matches(Facts()));
        Assert.True(a.Matches(Facts(level: 100, lang: "en")));
    }

    [Fact]
    public void Audience_filters_by_level_place_language_and_activity()
    {
        var school = Guid.NewGuid();
        var city = Guid.NewGuid();
        var a = new Audience { MinLevel = 5, MaxLevel = 10, SchoolId = school, CityId = city, Language = "en", ActiveWithinDays = 7 };
        Assert.False(a.IsEveryone);
        Assert.True(a.Matches(Facts(7, school, city, "en", Now.AddDays(-2))));
        Assert.False(a.Matches(Facts(4, school, city, "en", Now.AddDays(-2))));
        Assert.False(a.Matches(Facts(11, school, city, "en", Now.AddDays(-2))));
        Assert.False(a.Matches(Facts(7, Guid.NewGuid(), city, "en", Now.AddDays(-2))));
        Assert.False(a.Matches(Facts(7, school, Guid.NewGuid(), "en", Now.AddDays(-2))));
        Assert.False(a.Matches(Facts(7, school, city, "tr", Now.AddDays(-2))));
        Assert.False(a.Matches(Facts(7, school, city, "en", Now.AddDays(-8))));
        Assert.False(a.Matches(Facts(7, school, city, "en", null)));
    }

    [Fact]
    public void Audience_with_picked_people_only_matches_them()
    {
        var picked = Guid.NewGuid();
        var a = new Audience { UserIds = [picked] };
        Assert.True(a.Matches(Facts(id: picked)));
        Assert.False(a.Matches(Facts()));
    }

    [Theory]
    [InlineData(0, null, null, null)]
    [InlineData(10, 5, null, null)]
    [InlineData(null, null, "de", null)]
    [InlineData(null, null, null, 0)]
    [InlineData(null, null, null, 400)]
    public void Invalid_audiences_are_rejected(int? min, int? max, string? lang, int? days)
    {
        var a = new Audience { MinLevel = min, MaxLevel = max, Language = lang, ActiveWithinDays = days };
        Assert.Equal("AUDIENCE_INVALID", Assert.Throws<DomainException>(a.Validate).Code);
    }

    [Fact]
    public void Too_many_picked_people_are_rejected()
    {
        var a = new Audience { UserIds = Enumerable.Range(0, Audience.MaxUserIds + 1).Select(_ => Guid.NewGuid()).ToList() };
        Assert.Throws<DomainException>(a.Validate);
    }

    private static Announcement NewAnnouncement(DateTimeOffset? at = null, DateTimeOffset? until = null, string? link = null) =>
        Announcement.Create(new LocalizedText("Merhaba", "Hello"), new LocalizedText("Metin", "Text"), link, true, new Audience(), at,
            until ?? (at ?? Now).AddDays(7), Admin, Now);

    [Fact]
    public void Announcement_life_cycle()
    {
        var a = NewAnnouncement(Now.AddHours(2));
        Assert.Equal(AdminJobStatus.Scheduled, a.Status);
        Assert.False(a.IsDue(Now));
        Assert.True(a.IsDue(Now.AddHours(3)));
        a.Update(new LocalizedText("Yeni"), new LocalizedText("Metin"), "/quests", false, new Audience { MinLevel = 3 }, Now.AddHours(1),
            Now.AddDays(3), Now);
        Assert.Equal("Yeni", a.Title.Tr);
        a.Start(Now.AddHours(1));
        Assert.Equal(AdminJobStatus.Running, a.Status);
        Assert.Equal("JOB_STARTED", Assert.Throws<DomainException>(() =>
            a.Update(new LocalizedText("X"), new LocalizedText("Y"), null, true, new Audience(), null, Now.AddDays(2), Now)).Code);
        a.Count(true);
        a.Count(false);
        Assert.Equal(2, a.Processed);
        Assert.Equal(1, a.Recipients);
        a.Complete(Now.AddHours(2));
        Assert.Equal(AdminJobStatus.Done, a.Status);
        Assert.Equal("JOB_FINISHED", Assert.Throws<DomainException>(() => a.Cancel(Now)).Code);
    }

    [Fact]
    public void Announcement_rules()
    {
        Assert.Throws<DomainException>(() => NewAnnouncement(link: "https://evil.example"));
        Assert.Throws<DomainException>(() => NewAnnouncement(until: Now.AddMinutes(-1)));
        Assert.Throws<DomainException>(() => NewAnnouncement(until: Now.AddDays(91)));
        Assert.Throws<DomainException>(() => NewAnnouncement(Now.AddDays(400)));
        Assert.Equal("Hello", Announcement.Pick(new LocalizedText("Merhaba", "Hello"), "en"));
        Assert.Equal("Merhaba", Announcement.Pick(new LocalizedText("Merhaba"), "en"));
        Assert.Equal("Merhaba", Announcement.Pick(new LocalizedText("Merhaba", "Hello"), "tr"));
    }

    [Fact]
    public void Receipt_dismiss_keeps_the_first_time()
    {
        var r = AdminJobReceipt.Create(Guid.NewGuid(), Guid.NewGuid(), true, Now);
        r.Dismiss(Now.AddMinutes(1));
        r.Dismiss(Now.AddMinutes(5));
        Assert.Equal(Now.AddMinutes(1), r.DismissedAt);
    }

    [Fact]
    public void Bulk_grant_rules()
    {
        var limits = new AdminOpsSettings();
        BulkGrant Make(long gold = 100, long diamonds = 0, string? item = null, int qty = 0, string reason = "Bakım telafisi") =>
            BulkGrant.Create(gold, diamonds, item, qty, reason, true, null, new Audience(), null, limits, Admin, Now);

        var g = Make(item: "potion", qty: 3);
        Assert.Equal(3, g.ItemQuantity);
        Assert.StartsWith("bulk:", g.Reference);
        Assert.Equal(0, Make().ItemQuantity);
        Assert.Throws<DomainException>(() => Make(gold: -5));
        Assert.Throws<DomainException>(() => Make(gold: 0));
        Assert.Throws<DomainException>(() => Make(gold: limits.BulkMaxGold + 1));
        Assert.Throws<DomainException>(() => Make(diamonds: limits.BulkMaxDiamonds + 1));
        Assert.Throws<DomainException>(() => Make(item: "potion", qty: 0));
        Assert.Throws<DomainException>(() => Make(item: "potion", qty: 100));
        Assert.Throws<DomainException>(() => Make(reason: " "));
    }

    [Fact]
    public void Sanction_rules()
    {
        var user = Guid.NewGuid();
        var s = UserSanction.Create(user, SanctionKind.Suspend, "Spam", Now.AddDays(3), Admin, Now, 365);
        Assert.True(s.IsActive(Now));
        Assert.False(s.IsActive(Now.AddDays(4)));
        Assert.Equal(Now.AddDays(3), s.LockoutEnd);
        s.Lift(Admin, Now.AddDays(1));
        Assert.False(s.IsActive(Now.AddDays(1)));

        var ban = UserSanction.Create(user, SanctionKind.Ban, "Hile", Now.AddDays(1), Admin, Now, 365);
        Assert.Null(ban.Until); // bans have no end
        Assert.True(ban.IsActive(Now.AddYears(5)));
        Assert.Equal(UserSanction.Forever, ban.LockoutEnd);

        Assert.Throws<DomainException>(() => UserSanction.Create(user, SanctionKind.Suspend, "Spam", null, Admin, Now, 365));
        Assert.Throws<DomainException>(() => UserSanction.Create(user, SanctionKind.Suspend, "Spam", Now.AddDays(-1), Admin, Now, 365));
        Assert.Throws<DomainException>(() => UserSanction.Create(user, SanctionKind.Suspend, "Spam", Now.AddDays(30), Admin, Now, 7));
        Assert.Throws<DomainException>(() => UserSanction.Create(user, SanctionKind.Ban, "", null, Admin, Now, 365));
    }

    [Fact]
    public void Support_ticket_flow()
    {
        var user = Guid.NewGuid();
        var staff = Guid.NewGuid();
        var t = SupportTicket.Create(user, TicketKind.Bug, "  Uygulama çöktü  ", "Antrenman kaydederken", "/workouts/new", "1.2.3", "android", Now);
        Assert.Equal("Uygulama çöktü", t.Subject);
        Assert.Single(t.Messages);
        Assert.True(t.StaffUnread);
        Assert.False(t.UserUnread);

        t.Reply(staff, true, "Bakıyoruz", Now.AddMinutes(5));
        Assert.True(t.UserUnread);
        Assert.False(t.StaffUnread);
        Assert.True(t.SetStatus(TicketStatus.Solved, Now.AddMinutes(10)));
        Assert.False(t.SetStatus(TicketStatus.Solved, Now.AddMinutes(11)));

        t.SeenByUser();
        t.Reply(user, false, "Yine oldu", Now.AddMinutes(20));
        Assert.Equal(TicketStatus.Open, t.Status); // writing again re-opens
        Assert.True(t.StaffUnread);
        Assert.Equal(3, t.Messages.Count);

        Assert.Throws<DomainException>(() => SupportTicket.Create(user, TicketKind.Bug, "", "x", null, null, null, Now));
        Assert.Throws<DomainException>(() => SupportTicket.Create(user, TicketKind.Bug, "Konu", " ", null, null, null, Now));
        Assert.Throws<DomainException>(() => t.Reply(user, false, new string('x', SupportTicket.BodyMax + 1), Now));
    }

    [Fact]
    public void Settings_defaults_are_valid_and_checked()
    {
        new AdminOpsSettings().Validate();
        Assert.Throws<DomainException>(() => new AdminOpsSettings { BatchSize = 1 }.Validate());
        Assert.Throws<DomainException>(() => new AdminOpsSettings { ModeratorMaxSuspendDays = 30, MaxSuspendDays = 10 }.Validate());
        Assert.Throws<DomainException>(() => new AdminOpsSettings { ViewAsMinutes = 0 }.Validate());
        Assert.Throws<DomainException>(() => new AdminOpsSettings { Support = new SupportSettings { ScreenshotMaxMegabytes = 0 } }.Validate());
    }

    [Fact]
    public void Notification_labels_are_translated()
    {
        Assert.Equal("Çözüldü", NotificationTexts.Label("tr", "_ticketStatus", "Solved"));
        Assert.Equal("In review", NotificationTexts.Label("en", "_ticketStatus", "InReview"));
        Assert.Equal("elmas", NotificationTexts.Label("tr", "_currency", "diamonds"));
        Assert.Equal("missing", NotificationTexts.Label("en", "_ticketStatus", "missing"));
        // The reaction labels still work through the shared label groups.
        Assert.Equal("Tebrikler", NotificationTexts.Reaction("tr", "congrats"));
        Assert.Contains("announcement", NotificationTexts.Keys);
        Assert.DoesNotContain(NotificationTexts.Keys, k => k.StartsWith('_'));
    }
}
