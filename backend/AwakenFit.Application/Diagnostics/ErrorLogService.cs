using AwakenFit.Application.Common;
using AwakenFit.Domain.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Diagnostics;

public sealed record ClientErrorReport(string Message, string? Stack, string? Url, string? AppVersion);

public sealed record ErrorLogDto(long Id, DateTimeOffset CreatedAt, string Source, string Message, string? StackTrace,
    string? Path, string? TraceId, Guid? UserId, string? AppVersion, string? UserAgent);

public sealed record ErrorLogQuery(string? Source = null, string? Search = null, int Page = 1, int PageSize = 25);

public interface IErrorLogService
{
    Task RecordBackendAsync(Exception exception, string? path, string? traceId, Guid? userId, CancellationToken ct = default);
    Task RecordClientAsync(ClientErrorReport report, Guid? userId, string? userAgent, CancellationToken ct = default);
    Task<PagedResult<ErrorLogDto>> ListAsync(ErrorLogQuery query, CancellationToken ct = default);
}

/// <summary>O4 — persists scrubbed errors so admins can browse them in the panel.</summary>
public sealed class ErrorLogService(IAppDbContext db, IClock clock) : IErrorLogService
{
    public async Task RecordBackendAsync(Exception exception, string? path, string? traceId, Guid? userId, CancellationToken ct = default)
    {
        db.ErrorLogs.Add(ErrorLog.Create(ErrorSource.Backend,
            SensitiveDataScrubber.Scrub($"{exception.GetType().Name}: {exception.Message}")!,
            SensitiveDataScrubber.Scrub(exception.StackTrace),
            StripQuery(path), traceId, userId, null, null, clock.UtcNow));
        await db.SaveChangesAsync(ct);
    }

    public async Task RecordClientAsync(ClientErrorReport report, Guid? userId, string? userAgent, CancellationToken ct = default)
    {
        db.ErrorLogs.Add(ErrorLog.Create(ErrorSource.Frontend,
            SensitiveDataScrubber.Scrub(report.Message) ?? "(empty)",
            SensitiveDataScrubber.Scrub(report.Stack),
            StripQuery(report.Url), null, userId, report.AppVersion, userAgent, clock.UtcNow));
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<ErrorLogDto>> ListAsync(ErrorLogQuery query, CancellationToken ct = default)
    {
        var page = new PageRequest(query.Page, query.PageSize);
        var q = db.ErrorLogs.AsNoTracking();
        if (Enum.TryParse<ErrorSource>(query.Source, true, out var source)) q = q.Where(e => e.Source == source);
        if (!string.IsNullOrWhiteSpace(query.Search)) q = q.Where(e => e.Message.Contains(query.Search));

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(e => e.Id).Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        return new PagedResult<ErrorLogDto>(items.Select(e => new ErrorLogDto(e.Id, e.CreatedAt, e.Source.ToString(),
            e.Message, e.StackTrace, e.Path, e.TraceId, e.UserId, e.AppVersion, e.UserAgent)).ToList(),
            page.SafePage, page.SafePageSize, total);
    }

    /// <summary>Query strings may carry tokens or personal data, so only the path is kept.</summary>
    private static string? StripQuery(string? url)
    {
        if (string.IsNullOrEmpty(url)) return url;
        var cut = url.IndexOfAny(new[] { '?', '#' });
        return cut >= 0 ? url[..cut] : url;
    }
}
