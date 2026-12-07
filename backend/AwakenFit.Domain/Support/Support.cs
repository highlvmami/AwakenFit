namespace AwakenFit.Domain.Support;

public enum TicketKind { Bug, Suggestion, Other }

public enum TicketStatus { Open, InReview, Solved }

/// <summary>P4 — a bug report or suggestion with an optional screenshot and a reply thread.</summary>
public class SupportTicket
{
    public const int SubjectMax = 120;
    public const int BodyMax = 4000;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public TicketKind Kind { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public TicketStatus Status { get; private set; } = TicketStatus.Open;
    /// <summary>Where the user was (in-app path), app version and platform, filled by the client.</summary>
    public string? Page { get; private set; }
    public string? AppVersion { get; private set; }
    public string? Platform { get; private set; }
    public string? ScreenshotPath { get; private set; }
    public byte[]? ScreenshotNonce { get; private set; }
    public byte[]? ScreenshotTag { get; private set; }
    public int ScreenshotKeyVersion { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>The user has a staff reply or status change they have not seen.</summary>
    public bool UserUnread { get; private set; }
    /// <summary>Staff have a user message they have not seen.</summary>
    public bool StaffUnread { get; private set; } = true;
    public List<SupportMessage> Messages { get; private set; } = new();

    private SupportTicket() { }

    public static SupportTicket Create(Guid userId, TicketKind kind, string subject, string body, string? page, string? appVersion, string? platform,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(subject) || subject.Trim().Length > SubjectMax)
            throw new DomainException($"Subject is required (max {SubjectMax} characters)", "TICKET_INVALID");
        var t = new SupportTicket
        {
            UserId = userId, Kind = kind, Subject = subject.Trim(), Page = Clip(page, 200), AppVersion = Clip(appVersion, 40),
            Platform = Clip(platform, 40), CreatedAt = now, UpdatedAt = now,
        };
        t.Messages.Add(SupportMessage.Create(t.Id, userId, false, body, now));
        return t;
    }

    public SupportMessage Reply(Guid authorId, bool fromStaff, string body, DateTimeOffset now)
    {
        var m = SupportMessage.Create(Id, authorId, fromStaff, body, now);
        if (!fromStaff && Status is TicketStatus.Solved) Status = TicketStatus.Open; // the user re-opens by writing again
        Messages.Add(m);
        UpdatedAt = now;
        if (fromStaff) { UserUnread = true; StaffUnread = false; }
        else StaffUnread = true;
        return m;
    }

    public bool SetStatus(TicketStatus status, DateTimeOffset now)
    {
        if (Status == status) return false;
        Status = status;
        UpdatedAt = now;
        UserUnread = true;
        return true;
    }

    public void AttachScreenshot(string path, byte[] nonce, byte[] tag, int keyVersion)
    {
        ScreenshotPath = path;
        ScreenshotNonce = nonce;
        ScreenshotTag = tag;
        ScreenshotKeyVersion = keyVersion;
    }

    public void SeenByUser() => UserUnread = false;
    public void SeenByStaff() => StaffUnread = false;

    private static string? Clip(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length > max ? s.Trim()[..max] : s.Trim();
}

public class SupportMessage
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid TicketId { get; private set; }
    public Guid AuthorId { get; private set; }
    public bool FromStaff { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private SupportMessage() { }

    public static SupportMessage Create(Guid ticketId, Guid authorId, bool fromStaff, string body, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > SupportTicket.BodyMax)
            throw new DomainException($"Message is required (max {SupportTicket.BodyMax} characters)", "TICKET_INVALID");
        return new SupportMessage { TicketId = ticketId, AuthorId = authorId, FromStaff = fromStaff, Body = body.Trim(), CreatedAt = now };
    }
}
