namespace AwakenFit.Domain.Diagnostics;

public enum ErrorSource { Backend, Frontend }

/// <summary>O4 — an error captured from the API or reported by a client. Content must be scrubbed before creation.</summary>
public class ErrorLog
{
    public const int MaxMessage = 2000;
    public const int MaxStack = 8000;

    public long Id { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public ErrorSource Source { get; private set; }
    public string Message { get; private set; } = string.Empty;
    public string? StackTrace { get; private set; }
    public string? Path { get; private set; }
    public string? TraceId { get; private set; }
    public Guid? UserId { get; private set; }
    public string? AppVersion { get; private set; }
    public string? UserAgent { get; private set; }

    private ErrorLog() { }

    public static ErrorLog Create(ErrorSource source, string message, string? stackTrace, string? path,
        string? traceId, Guid? userId, string? appVersion, string? userAgent, DateTimeOffset now) => new()
    {
        CreatedAt = now,
        Source = source,
        Message = Cut(message, MaxMessage) ?? "(empty)",
        StackTrace = Cut(stackTrace, MaxStack),
        Path = Cut(path, 500),
        TraceId = Cut(traceId, 100),
        UserId = userId,
        AppVersion = Cut(appVersion, 40),
        UserAgent = Cut(userAgent, 300),
    };

    private static string? Cut(string? s, int max) =>
        string.IsNullOrEmpty(s) ? null : (s.Length <= max ? s : s[..max]);
}
