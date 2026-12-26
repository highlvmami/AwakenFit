using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Application.Workouts;
using AwakenFit.Domain;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

public interface ITagService
{
    Task<WorkoutTagsDto> GetAsync(Guid workoutId, CancellationToken ct = default);
    Task<WorkoutTagsDto> TagAsync(Guid workoutId, TagFriendsRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<IncomingTagDto>> IncomingAsync(CancellationToken ct = default);
    Task<IncomingTagDto> AcceptAsync(Guid tagId, CancellationToken ct = default);
    Task DeclineAsync(Guid tagId, CancellationToken ct = default);
}

/// <summary>
/// Halı saha (spec §5): the player tags friends on a photo-proof match. A friend who accepts gets the match in their own
/// history and both get a small team bonus (CHA). The bonus does not grow with the number of people tagged.
/// </summary>
public sealed class TagService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IFriendGraph graph,
    ISocialService social,
    IProgressionService progression,
    ICompetitionTracker tracker,
    INotifier notifier) : ITagService
{
    public async Task<WorkoutTagsDto> GetAsync(Guid workoutId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var (workout, canTag) = await OwnedAsync(me, workoutId, ct);
        return await DtoAsync(me, workout.Id, canTag, ct);
    }

    public async Task<WorkoutTagsDto> TagAsync(Guid workoutId, TagFriendsRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetCompetitionAsync(ct)).Team;
        var (workout, canTag) = await OwnedAsync(me, workoutId, ct);
        if (!canTag) throw new DomainException("Friends can be tagged only on your own photo-proof match", "TAG_INVALID");
        var existing = await db.WorkoutTags.Where(t => t.WorkoutId == workoutId).Select(t => t.TaggedUserId).ToListAsync(ct);
        var wanted = (r.UserIds ?? []).Distinct().Where(u => u != me && !existing.Contains(u)).ToList();
        if (existing.Count + wanted.Count > s.MaxTagsPerWorkout) throw new DomainException($"At most {s.MaxTagsPerWorkout} friends per match", "TAG_LIMIT");
        var now = clock.UtcNow;
        var added = new List<Guid>();
        foreach (var friend in wanted)
        {
            if (!await graph.AreFriendsAsync(me, friend, ct) || await graph.BlockedEitherWayAsync(me, friend, ct))
                throw new DomainException("You can only tag friends", "TAG_NOT_FRIENDS");
            db.WorkoutTags.Add(WorkoutTag.Create(workoutId, me, friend, now));
            added.Add(friend);
        }
        await db.SaveChangesAsync(ct);
        foreach (var friend in added)
            await notifier.NotifyAsync(friend, NotificationTypes.Tag, new Dictionary<string, string> { ["user"] = user.UserName ?? "?" }, "/tags",
                $"tag:{workoutId}:{friend}", ct);
        return await DtoAsync(me, workoutId, true, ct);
    }

    public async Task<IReadOnlyList<IncomingTagDto>> IncomingAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetCompetitionAsync(ct)).Team;
        var since = clock.UtcNow.AddDays(-s.ExpireDays);
        var tags = await db.WorkoutTags.AsNoTracking().Where(t => t.TaggedUserId == me && t.Status == TagStatus.Pending && t.CreatedAt >= since)
            .OrderByDescending(t => t.CreatedAt).ToListAsync(ct);
        return await IncomingDtosAsync(me, tags, ct);
    }

    public async Task<IncomingTagDto> AcceptAsync(Guid tagId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetCompetitionAsync(ct);
        var tag = await db.WorkoutTags.FirstOrDefaultAsync(t => t.Id == tagId && t.TaggedUserId == me, ct) ?? throw new NotFoundException("Tag not found");
        var now = clock.UtcNow;
        if (tag.ExpireIfStale(now, s.Team.ExpireDays))
        {
            await db.SaveChangesAsync(ct);
            throw new DomainException("This tag has expired", "TAG_CLOSED");
        }
        if (tag.Status != TagStatus.Pending) throw new DomainException("This tag was already answered", "TAG_CLOSED");
        var original = await db.Workouts.AsNoTracking().Include(w => w.Exercises).FirstOrDefaultAsync(w => w.Id == tag.WorkoutId && w.DeletedAt == null, ct)
            ?? throw new DomainException("The match was deleted", "TAG_CLOSED");
        if (await graph.BlockedEitherWayAsync(me, original.UserId, ct)) throw new NotFoundException("Tag not found");

        // The same daily limit as logging a photo match yourself (B7).
        var rules = await settings.GetWorkoutRulesAsync(ct);
        var (dayStart, dayEnd) = WorkoutService.LocalDay(original.StartedAt, original.TimeZoneId);
        var photoSports = await db.Sports.AsNoTracking().Where(x => x.RequiresPhoto).Select(x => x.Id).ToListAsync(ct);
        if (await db.Workouts.CountAsync(w => w.UserId == me && w.DeletedAt == null && photoSports.Contains(w.SportId)
                && w.StartedAt >= dayStart && w.StartedAt < dayEnd, ct) >= rules.MaxPhotoWorkoutsPerDay)
            throw new DomainException($"At most {rules.MaxPhotoWorkoutsPerDay} photo workouts per day", "PHOTO_DAILY_LIMIT");

        var copy = Workout.CopyForTag(original, me, $"tag:{tag.Id:N}", now);
        db.Workouts.Add(copy);
        tag.Accept(copy.Id, now);
        // Team bonus: once per match for the player who tagged, once for each friend who joined.
        var day = CompetitionLedger.Day(now);
        if (!await db.RewardGrants.AnyAsync(g => g.UserId == original.UserId && g.Kind == GrantKinds.Team && g.SourceId == original.Id, ct))
            db.RewardGrants.Add(RewardGrant.Create(original.UserId, GrantKinds.Team, original.Id, "team", s.Team.Reward, day, now));
        db.RewardGrants.Add(RewardGrant.Create(me, GrantKinds.Team, copy.Id, "team", s.Team.Reward, day, now));
        await db.SaveChangesAsync(ct);

        await progression.RebuildAsync(me, dayStart.AddDays(-1), ct);
        await progression.RebuildAsync(original.UserId, now, ct);
        await tracker.RefreshAsync(me, ct);
        await notifier.NotifyAsync(original.UserId, NotificationTypes.Tag, "tag-accepted", new Dictionary<string, string> { ["user"] = user.UserName ?? "?" },
            "/history", $"tag-accepted:{tag.Id}", ct);
        return (await IncomingDtosAsync(me, [tag], ct))[0];
    }

    public async Task DeclineAsync(Guid tagId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var tag = await db.WorkoutTags.FirstOrDefaultAsync(t => t.Id == tagId && t.TaggedUserId == me, ct) ?? throw new NotFoundException("Tag not found");
        tag.Decline(clock.UtcNow);
        await db.SaveChangesAsync(ct);
    }

    private async Task<(Workout Workout, bool CanTag)> OwnedAsync(Guid me, Guid workoutId, CancellationToken ct)
    {
        var w = await db.Workouts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == workoutId && x.UserId == me && x.DeletedAt == null, ct)
            ?? throw new NotFoundException("Workout not found");
        var photoSport = await db.Sports.AsNoTracking().AnyAsync(x => x.Id == w.SportId && x.RequiresPhoto, ct);
        return (w, photoSport && w.TaggedFromWorkoutId is null && w.PhotoId is not null);
    }

    private async Task<WorkoutTagsDto> DtoAsync(Guid me, Guid workoutId, bool canTag, CancellationToken ct)
    {
        var s = (await settings.GetCompetitionAsync(ct)).Team;
        var tags = await db.WorkoutTags.AsNoTracking().Where(t => t.WorkoutId == workoutId).OrderBy(t => t.CreatedAt).ToListAsync(ct);
        var cards = await social.CardsAsync(me, tags.Select(t => t.TaggedUserId), ct);
        return new WorkoutTagsDto(workoutId, canTag, tags.Where(t => cards.ContainsKey(t.TaggedUserId))
            .Select(t => new TaggedFriendDto(cards[t.TaggedUserId], t.Status)).ToList(), s.MaxTagsPerWorkout, s.Reward);
    }

    private async Task<List<IncomingTagDto>> IncomingDtosAsync(Guid me, IReadOnlyList<WorkoutTag> tags, CancellationToken ct)
    {
        var ids = tags.Select(t => t.WorkoutId).ToList();
        var workouts = await db.Workouts.AsNoTracking().Where(w => ids.Contains(w.Id)).ToDictionaryAsync(w => w.Id, ct);
        var cards = await social.CardsAsync(me, tags.Select(t => t.OwnerId), ct);
        return tags.Where(t => workouts.ContainsKey(t.WorkoutId) && cards.ContainsKey(t.OwnerId)).Select(t =>
        {
            var w = workouts[t.WorkoutId];
            return new IncomingTagDto(t.Id, cards[t.OwnerId], w.Id, w.SportId, w.StartedAt, w.DurationSeconds, w.Intensity, w.PhotoId, t.Status, t.CreatedAt);
        }).ToList();
    }
}
