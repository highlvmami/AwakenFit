using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Workouts;

public interface IReviewService
{
    Task<PagedResult<ReviewItemDto>> ListAsync(ReviewQuery query, CancellationToken ct = default);
    Task<int> PendingCountAsync(CancellationToken ct = default);
    Task<ReviewItemDto> ApproveAsync(Guid workoutId, CancellationToken ct = default);
    Task<ReviewItemDto> RejectAsync(Guid workoutId, ReviewDecisionRequest request, CancellationToken ct = default);
    /// <summary>B1/B7 — the route of a workout in the queue (to judge a GPS flag). Audited.</summary>
    Task<RouteDto> RouteAsync(Guid workoutId, CancellationToken ct = default);
}

/// <summary>Admin queue for suspicious photo-proof workouts (similar photo, unusually long session).</summary>
public sealed class ReviewService(IAppDbContext db, IUserDirectory users, IAuditService audit, IClock clock,
    Progression.IProgressionService progression, Competition.ICompetitionTracker competition, IWorkoutExtras extras) : IReviewService
{
    public async Task<RouteDto> RouteAsync(Guid workoutId, CancellationToken ct = default)
    {
        // Only workouts that went through the queue: staff cannot browse anyone's routes.
        var w = await db.Workouts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == workoutId && x.ReviewReason != null, ct)
            ?? throw new NotFoundException("Workout not found");
        var route = await extras.RouteAsync(w.Id, null, ct);
        audit.Record(AuditActions.RouteViewed, nameof(Workout), w.Id.ToString(), null, new { userId = w.UserId });
        await db.SaveChangesAsync(ct);
        return route;
    }

    public async Task<PagedResult<ReviewItemDto>> ListAsync(ReviewQuery query, CancellationToken ct = default)
    {
        var page = new PageRequest(query.Page, query.PageSize);
        var q = db.Workouts.AsNoTracking().Where(w => w.ReviewStatus == query.Status && w.DeletedAt == null);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(w => w.CreatedAt).Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        var photoIds = rows.Where(r => r.PhotoId != null).Select(r => r.PhotoId!.Value).ToList();
        var similar = await db.WorkoutPhotos.AsNoTracking().Where(p => photoIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.SimilarToPhotoId, ct);
        var names = await users.GetUserNamesAsync(rows.Select(r => r.UserId).Distinct(), ct);
        var items = rows.Select(w => ToDto(w, names, w.PhotoId is { } p && similar.TryGetValue(p, out var s) ? s : null)).ToList();
        return new PagedResult<ReviewItemDto>(items, page.SafePage, page.SafePageSize, total);
    }

    public Task<int> PendingCountAsync(CancellationToken ct = default) =>
        db.Workouts.CountAsync(w => w.ReviewStatus == ReviewStatus.PendingReview && w.DeletedAt == null, ct);

    public async Task<ReviewItemDto> ApproveAsync(Guid workoutId, CancellationToken ct = default)
    {
        var w = await db.Workouts.FirstOrDefaultAsync(x => x.Id == workoutId, ct) ?? throw new NotFoundException("Workout not found");
        var before = w.ReviewStatus;
        w.Approve(clock.UtcNow);
        audit.Record(AuditActions.WorkoutApproved, nameof(Workout), w.Id.ToString(), new { status = before }, new { status = w.ReviewStatus });
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(w.UserId, w.StartedAt.AddDays(-1), ct);
        await competition.RefreshAsync(w.UserId, ct);
        return ToDto(w, await users.GetUserNamesAsync([w.UserId], ct), null);
    }

    public async Task<ReviewItemDto> RejectAsync(Guid workoutId, ReviewDecisionRequest request, CancellationToken ct = default)
    {
        var w = await db.Workouts.FirstOrDefaultAsync(x => x.Id == workoutId, ct) ?? throw new NotFoundException("Workout not found");
        var before = new { status = w.ReviewStatus, reason = w.ReviewReason };
        w.Reject(request.Reason ?? string.Empty, clock.UtcNow);
        audit.Record(AuditActions.WorkoutRejected, nameof(Workout), w.Id.ToString(), before, new { status = w.ReviewStatus, reason = w.ReviewReason });
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(w.UserId, w.StartedAt.AddDays(-1), ct);
        await competition.RefreshAsync(w.UserId, ct);
        return ToDto(w, await users.GetUserNamesAsync([w.UserId], ct), null);
    }

    private static ReviewItemDto ToDto(Workout w, IReadOnlyDictionary<Guid, string> names, Guid? similarTo) =>
        new(w.Id, w.UserId, names.TryGetValue(w.UserId, out var n) ? n : "?", w.SportId, w.StartedAt, w.DurationSeconds,
            w.Intensity, w.Notes, w.ReviewStatus, w.ReviewReason, w.PhotoId, similarTo, w.CreatedAt);
}
