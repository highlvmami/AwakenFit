using AwakenFit.Domain.Catalog;

namespace AwakenFit.Domain.Operations;

/// <summary>
/// Stage 13 — who an announcement (P1) or a bulk grant (spec §10) goes to. Every filter is optional; an empty audience is everyone.
/// Levels are the normal (post-prestige) level.
/// </summary>
public sealed record Audience
{
    public const int MaxUserIds = 500;

    public int? MinLevel { get; init; }
    public int? MaxLevel { get; init; }
    public Guid? SchoolId { get; init; }
    public Guid? CityId { get; init; }
    /// <summary>"tr" or "en"; null for both.</summary>
    public string? Language { get; init; }
    /// <summary>Only people who opened the app within this many days.</summary>
    public int? ActiveWithinDays { get; init; }
    /// <summary>Exact people (then the other filters still apply).</summary>
    public List<Guid> UserIds { get; init; } = new();

    public bool IsEveryone => MinLevel is null && MaxLevel is null && SchoolId is null && CityId is null && Language is null
                              && ActiveWithinDays is null && UserIds.Count == 0;

    public void Validate()
    {
        if (MinLevel is < 1 || MaxLevel is < 1) throw new DomainException("Levels start at 1", "AUDIENCE_INVALID");
        if (MinLevel is { } a && MaxLevel is { } b && a > b) throw new DomainException("Minimum level is above the maximum", "AUDIENCE_INVALID");
        if (Language is not null and not "tr" and not "en") throw new DomainException("Language must be tr or en", "AUDIENCE_INVALID");
        if (ActiveWithinDays is < 1 or > 365) throw new DomainException("Active days must be 1-365", "AUDIENCE_INVALID");
        if (UserIds.Count > MaxUserIds) throw new DomainException($"At most {MaxUserIds} people can be picked by hand", "AUDIENCE_INVALID");
    }

    /// <summary>Pure match against what is known about one user.</summary>
    public bool Matches(AudienceFacts f)
    {
        if (UserIds.Count > 0 && !UserIds.Contains(f.UserId)) return false;
        if (MinLevel is { } min && f.Level < min) return false;
        if (MaxLevel is { } max && f.Level > max) return false;
        if (SchoolId is { } s && f.SchoolId != s) return false;
        if (CityId is { } c && f.CityId != c) return false;
        if (Language is { } l && !string.Equals(f.Language, l, StringComparison.OrdinalIgnoreCase)) return false;
        if (ActiveWithinDays is { } d && (f.LastSeenAt is not { } seen || seen < f.Now.AddDays(-d))) return false;
        return true;
    }
}

public sealed record AudienceFacts(Guid UserId, int Level, Guid? SchoolId, Guid? CityId, string Language, DateTimeOffset? LastSeenAt,
    DateTimeOffset Now);

public enum AdminJobStatus { Scheduled, Running, Done, Cancelled }

/// <summary>Shared life cycle of jobs that walk every user in batches (announcements, bulk grants).</summary>
public abstract class AdminJob
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public Audience Audience { get; protected set; } = new();
    public AdminJobStatus Status { get; protected set; }
    /// <summary>When delivery may start (null = right away).</summary>
    public DateTimeOffset? ScheduledAt { get; protected set; }
    public DateTimeOffset? StartedAt { get; protected set; }
    public DateTimeOffset? CompletedAt { get; protected set; }
    /// <summary>Users looked at so far (matched or not).</summary>
    public int Processed { get; protected set; }
    /// <summary>Users that matched the audience and got it.</summary>
    public int Recipients { get; protected set; }
    public Guid CreatedBy { get; protected set; }
    public DateTimeOffset CreatedAt { get; protected set; }

    public bool IsDue(DateTimeOffset now) => Status is AdminJobStatus.Running
                                             || (Status is AdminJobStatus.Scheduled && (ScheduledAt is null || ScheduledAt <= now));

    public void Start(DateTimeOffset now)
    {
        if (Status is AdminJobStatus.Scheduled) { Status = AdminJobStatus.Running; StartedAt = now; }
    }

    public void Count(bool matched)
    {
        Processed++;
        if (matched) Recipients++;
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status is AdminJobStatus.Running) { Status = AdminJobStatus.Done; CompletedAt = now; }
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status is AdminJobStatus.Done or AdminJobStatus.Cancelled)
            throw new DomainException("This job has already finished", "JOB_FINISHED");
        Status = AdminJobStatus.Cancelled;
        CompletedAt = now;
    }

    protected void EnsureEditable()
    {
        if (Status is not AdminJobStatus.Scheduled) throw new DomainException("Only jobs that have not started can be changed", "JOB_STARTED");
    }
}

/// <summary>One user handled by a job. Makes batches safe to repeat and keeps the in-app banner state (P1).</summary>
public class AdminJobReceipt
{
    public Guid JobId { get; private set; }
    public Guid UserId { get; private set; }
    public bool Matched { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DismissedAt { get; private set; }

    private AdminJobReceipt() { }

    public static AdminJobReceipt Create(Guid jobId, Guid userId, bool matched, DateTimeOffset now) =>
        new() { JobId = jobId, UserId = userId, Matched = matched, CreatedAt = now };

    public void Dismiss(DateTimeOffset now) => DismissedAt ??= now;
}

/// <summary>P1 — an in-app (banner + notification list) and push announcement, optionally targeted and scheduled.</summary>
public class Announcement : AdminJob
{
    public const int TitleMax = 120;
    public const int BodyMax = 2000;

    public LocalizedText Title { get; private set; } = new("");
    public LocalizedText Body { get; private set; } = new("");
    /// <summary>In-app link opened from the banner or the notification.</summary>
    public string? Link { get; private set; }
    /// <summary>Also send a phone/browser push (users' own push and quiet-hour choices still apply).</summary>
    public bool Push { get; private set; }
    /// <summary>The banner is shown until this moment.</summary>
    public DateTimeOffset VisibleUntil { get; private set; }

    private Announcement() { }

    public static Announcement Create(LocalizedText title, LocalizedText body, string? link, bool push, Audience audience,
        DateTimeOffset? scheduledAt, DateTimeOffset visibleUntil, Guid createdBy, DateTimeOffset now)
    {
        var a = new Announcement { CreatedBy = createdBy, CreatedAt = now, Status = AdminJobStatus.Scheduled };
        a.Set(title, body, link, push, audience, scheduledAt, visibleUntil, now);
        return a;
    }

    public void Update(LocalizedText title, LocalizedText body, string? link, bool push, Audience audience, DateTimeOffset? scheduledAt,
        DateTimeOffset visibleUntil, DateTimeOffset now)
    {
        EnsureEditable();
        Set(title, body, link, push, audience, scheduledAt, visibleUntil, now);
    }

    private void Set(LocalizedText title, LocalizedText body, string? link, bool push, Audience audience, DateTimeOffset? scheduledAt,
        DateTimeOffset visibleUntil, DateTimeOffset now)
    {
        audience.Validate();
        if (link is { Length: > 300 }) throw new DomainException("Link is too long", "ANNOUNCEMENT_INVALID");
        if (link is not null && !link.StartsWith('/')) throw new DomainException("Links must be in-app paths starting with /", "ANNOUNCEMENT_INVALID");
        var start = scheduledAt ?? now;
        if (scheduledAt is { } at && at > now.AddDays(365)) throw new DomainException("Schedule at most a year ahead", "ANNOUNCEMENT_INVALID");
        if (visibleUntil <= start) throw new DomainException("The banner must stay visible after it is sent", "ANNOUNCEMENT_INVALID");
        if (visibleUntil > start.AddDays(90)) throw new DomainException("A banner can stay at most 90 days", "ANNOUNCEMENT_INVALID");
        Title = title;
        Body = body;
        Link = string.IsNullOrWhiteSpace(link) ? null : link.Trim();
        Push = push;
        Audience = audience;
        ScheduledAt = scheduledAt;
        VisibleUntil = visibleUntil;
    }

    public static string Pick(LocalizedText text, string? language) =>
        language == "en" && !string.IsNullOrWhiteSpace(text.En) ? text.En! : text.Tr;
}

/// <summary>Spec §10 — gold, diamonds and/or an item sent to many users at once.</summary>
public class BulkGrant : AdminJob
{
    public long Gold { get; private set; }
    public long Diamonds { get; private set; }
    public string? ItemKey { get; private set; }
    public int ItemQuantity { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    /// <summary>Tell each recipient with a notification.</summary>
    public bool Notify { get; private set; }
    /// <summary>Optional text shown in that notification.</summary>
    public LocalizedText? Message { get; private set; }

    private BulkGrant() { }

    public static BulkGrant Create(long gold, long diamonds, string? itemKey, int quantity, string reason, bool notify, LocalizedText? message,
        Audience audience, DateTimeOffset? scheduledAt, AdminOpsSettings limits, Guid createdBy, DateTimeOffset now)
    {
        audience.Validate();
        if (gold < 0 || diamonds < 0) throw new DomainException("Bulk grants can only give, not take", "BULK_INVALID");
        if (gold > limits.BulkMaxGold || diamonds > limits.BulkMaxDiamonds) throw new DomainException("Amount is above the bulk limit", "BULK_INVALID");
        itemKey = string.IsNullOrWhiteSpace(itemKey) ? null : itemKey.Trim();
        if (itemKey is not null && quantity is < 1 or > 99) throw new DomainException("Quantity must be 1-99", "BULK_INVALID");
        if (gold == 0 && diamonds == 0 && itemKey is null) throw new DomainException("Nothing to give", "BULK_INVALID");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 200) throw new DomainException("A reason (max 200 characters) is required", "BULK_INVALID");
        if (scheduledAt is { } at && at > now.AddDays(365)) throw new DomainException("Schedule at most a year ahead", "BULK_INVALID");
        return new BulkGrant
        {
            Gold = gold, Diamonds = diamonds, ItemKey = itemKey, ItemQuantity = itemKey is null ? 0 : quantity, Reason = reason.Trim(),
            Notify = notify, Message = message, Audience = audience, ScheduledAt = scheduledAt, CreatedBy = createdBy, CreatedAt = now,
            Status = AdminJobStatus.Scheduled,
        };
    }

    public string Reference => $"bulk:{Id:N}";
}

public enum SanctionKind { Suspend, Ban }

/// <summary>Spec §10 — an account suspension (until a date) or ban (until lifted). Sign-in stays blocked while it is active.</summary>
public class UserSanction
{
    public const int ReasonMax = 500;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public SanctionKind Kind { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    /// <summary>End of a suspension; null for a ban.</summary>
    public DateTimeOffset? Until { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LiftedAt { get; private set; }
    public Guid? LiftedBy { get; private set; }

    private UserSanction() { }

    public static UserSanction Create(Guid userId, SanctionKind kind, string reason, DateTimeOffset? until, Guid createdBy, DateTimeOffset now,
        int maxSuspendDays)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > ReasonMax)
            throw new DomainException($"A reason (max {ReasonMax} characters) is required", "SANCTION_INVALID");
        if (kind is SanctionKind.Suspend)
        {
            if (until is not { } u || u <= now) throw new DomainException("A suspension needs an end date in the future", "SANCTION_INVALID");
            if (u > now.AddDays(maxSuspendDays)) throw new DomainException($"A suspension can last at most {maxSuspendDays} days", "SANCTION_INVALID");
        }
        else until = null;
        return new UserSanction { UserId = userId, Kind = kind, Reason = reason.Trim(), Until = until, CreatedBy = createdBy, CreatedAt = now };
    }

    public bool IsActive(DateTimeOffset now) => LiftedAt is null && (Until is null || Until > now);

    public void Lift(Guid by, DateTimeOffset now)
    {
        if (LiftedAt is not null) return;
        LiftedAt = now;
        LiftedBy = by;
    }

    /// <summary>The lockout end written to the account.</summary>
    public DateTimeOffset LockoutEnd => Until ?? Forever;

    /// <summary>Far enough for "until lifted" and safe for every database provider (unlike <see cref="DateTimeOffset.MaxValue"/>).</summary>
    public static readonly DateTimeOffset Forever = new(9000, 1, 1, 0, 0, 0, TimeSpan.Zero);
}

/// <summary>Stage 13 settings (key "admin-ops").</summary>
public sealed class AdminOpsSettings
{
    public const string SettingKey = "admin-ops";

    /// <summary>Users handled per worker pass for announcements and bulk grants.</summary>
    public int BatchSize { get; set; } = 200;
    public long BulkMaxGold { get; set; } = 1_000_000;
    public long BulkMaxDiamonds { get; set; } = 10_000;
    /// <summary>Moderators may suspend up to this many days; bans and longer suspensions need an Admin.</summary>
    public int ModeratorMaxSuspendDays { get; set; } = 7;
    public int MaxSuspendDays { get; set; } = 365;
    /// <summary>P2 — lifetime of a read-only view-as-user token.</summary>
    public int ViewAsMinutes { get; set; } = 15;
    /// <summary>G8 — days between "delete my account" and the actual deletion (the user can cancel meanwhile).</summary>
    public int DeletionGraceDays { get; set; } = 7;
    /// <summary>G8 — one data export per this many minutes per user.</summary>
    public int ExportCooldownMinutes { get; set; } = 10;
    /// <summary>Default banner life when an announcement does not say.</summary>
    public int AnnouncementDefaultDays { get; set; } = 7;
    public SupportSettings Support { get; set; } = new();

    public void Validate()
    {
        if (BatchSize is < 10 or > 5000) throw new DomainException("Batch size must be 10-5000", "SETTINGS_INVALID");
        if (BulkMaxGold is < 0 or > 100_000_000 || BulkMaxDiamonds is < 0 or > 1_000_000) throw new DomainException("Bulk limits are out of range", "SETTINGS_INVALID");
        if (ModeratorMaxSuspendDays is < 0 or > 365 || MaxSuspendDays is < 1 or > 3650 || ModeratorMaxSuspendDays > MaxSuspendDays)
            throw new DomainException("Suspension limits are out of range", "SETTINGS_INVALID");
        if (ViewAsMinutes is < 1 or > 120) throw new DomainException("View-as minutes must be 1-120", "SETTINGS_INVALID");
        if (DeletionGraceDays is < 1 or > 60) throw new DomainException("Deletion grace must be 1-60 days", "SETTINGS_INVALID");
        if (ExportCooldownMinutes is < 0 or > 1440) throw new DomainException("Export cooldown must be 0-1440 minutes", "SETTINGS_INVALID");
        if (AnnouncementDefaultDays is < 1 or > 90) throw new DomainException("Banner days must be 1-90", "SETTINGS_INVALID");
        Support.Validate();
    }
}

/// <summary>P4 — support ticket limits.</summary>
public sealed class SupportSettings
{
    public bool Enabled { get; set; } = true;
    public int MaxOpenTickets { get; set; } = 5;
    public int MaxTicketsPerDay { get; set; } = 5;
    public int MaxMessagesPerDay { get; set; } = 30;
    public int ScreenshotMaxMegabytes { get; set; } = 8;
    public int ScreenshotMaxDimension { get; set; } = 1600;
    public int ScreenshotJpegQuality { get; set; } = 80;

    public void Validate()
    {
        if (MaxOpenTickets is < 1 or > 100 || MaxTicketsPerDay is < 1 or > 100 || MaxMessagesPerDay is < 1 or > 1000)
            throw new DomainException("Support limits are out of range", "SETTINGS_INVALID");
        if (ScreenshotMaxMegabytes is < 1 or > 25 || ScreenshotMaxDimension is < 320 or > 4096 || ScreenshotJpegQuality is < 30 or > 100)
            throw new DomainException("Screenshot limits are out of range", "SETTINGS_INVALID");
    }
}
