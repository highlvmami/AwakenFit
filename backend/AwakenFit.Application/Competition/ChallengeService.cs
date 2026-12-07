using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

public interface IChallengeService
{
    Task<ChallengesDto> ListAsync(CancellationToken ct = default);
    Task<ChallengeDto> CreateAsync(CreateChallengeRequest request, CancellationToken ct = default);
    Task<ChallengeDto> AcceptAsync(Guid id, CancellationToken ct = default);
    /// <summary>The opponent declines; the challenger cancels.</summary>
    Task<ChallengesDto> DeclineAsync(Guid id, CancellationToken ct = default);
}

/// <summary>D7 — timed duels between friends on a training metric. Scores follow the ledger (see CompetitionTracker).</summary>
public sealed class ChallengeService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IUserDirectory users,
    IFriendGraph graph,
    ISocialService social,
    INotifier notifier,
    IRealtime realtime,
    IProfanityService profanity,
    ICompetitionTracker tracker) : IChallengeService
{
    public const int FinishedShown = 20;

    public async Task<ChallengesDto> ListAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetCompetitionAsync(ct)).Challenge;
        var open = await db.Challenges.AsNoTracking()
            .Where(c => (c.ChallengerId == me || c.OpponentId == me) && (c.Status == ChallengeStatus.Pending || c.Status == ChallengeStatus.Active))
            .OrderByDescending(c => c.CreatedAt).ToListAsync(ct);
        var finished = await db.Challenges.AsNoTracking()
            .Where(c => (c.ChallengerId == me || c.OpponentId == me) && c.Status != ChallengeStatus.Pending && c.Status != ChallengeStatus.Active)
            .OrderByDescending(c => c.FinishedAt ?? c.CreatedAt).Take(FinishedShown).ToListAsync(ct);
        var dtos = await DtosAsync(me, open.Concat(finished).ToList(), ct);
        ChallengeDto Get(Challenge c) => dtos[c.Id];
        return new ChallengesDto(
            open.Where(c => c.Status == ChallengeStatus.Pending && c.OpponentId == me && dtos.ContainsKey(c.Id)).Select(Get).ToList(),
            open.Where(c => c.Status == ChallengeStatus.Pending && c.ChallengerId == me && dtos.ContainsKey(c.Id)).Select(Get).ToList(),
            open.Where(c => c.Status == ChallengeStatus.Active && dtos.ContainsKey(c.Id)).OrderBy(c => c.EndsAt).Select(Get).ToList(),
            finished.Where(c => dtos.ContainsKey(c.Id)).Select(Get).ToList(),
            s.DurationDays, s.WinReward, s.TieReward, s.MaxActivePerUser);
    }

    public async Task<ChallengeDto> CreateAsync(CreateChallengeRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetCompetitionAsync(ct)).Challenge;
        var other = r.UserId is { } id ? await users.GetAsync(id, ct)
            : !string.IsNullOrWhiteSpace(r.UserName) ? await users.FindByUserNameAsync(r.UserName, ct) : null;
        if (other is null) throw new NotFoundException("Hunter not found");
        if (other.Id == me) throw new DomainException("You cannot challenge yourself", "CHALLENGE_SELF");
        if (await graph.BlockedEitherWayAsync(me, other.Id, ct)) throw new NotFoundException("Hunter not found");
        if (!await graph.AreFriendsAsync(me, other.Id, ct)) throw new ForbiddenAppException("CHALLENGE_NOT_FRIENDS", "You can only challenge friends");
        if (!s.DurationDays.Contains(r.DurationDays)) throw new DomainException("Choose one of the offered lengths", "CHALLENGE_INVALID");
        if (r.Metric == ChallengeMetric.ExerciseReps
            && (r.ExerciseId is not { } ex || !await db.Exercises.AnyAsync(e => e.Id == ex, ct)))
            throw new DomainException("Choose an exercise", "CHALLENGE_INVALID");
        async Task<int> OpenOf(Guid u) => await db.Challenges.CountAsync(c => (c.ChallengerId == u || c.OpponentId == u)
            && (c.Status == ChallengeStatus.Pending || c.Status == ChallengeStatus.Active), ct);
        if (await OpenOf(me) >= s.MaxActivePerUser) throw new DomainException($"At most {s.MaxActivePerUser} open challenges", "CHALLENGE_LIMIT");
        if (await OpenOf(other.Id) >= s.MaxActivePerUser) throw new DomainException("Your friend has too many open challenges", "CHALLENGE_LIMIT");
        if (await db.Challenges.AnyAsync(c => c.Status == ChallengeStatus.Pending
                && ((c.ChallengerId == me && c.OpponentId == other.Id) || (c.ChallengerId == other.Id && c.OpponentId == me)), ct))
            throw new DomainException("There is already an open challenge between you", "CHALLENGE_PENDING");

        // O7 — the optional message is masked like chat text.
        var message = string.IsNullOrWhiteSpace(r.Message) ? null : (await profanity.GetAsync(ct)).Mask(r.Message.Trim());
        var challenge = Challenge.Create(me, other.Id, r.Metric, r.ExerciseId, r.DurationDays, message, clock.UtcNow);
        db.Challenges.Add(challenge);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(other.Id, NotificationTypes.Challenge, new Dictionary<string, string>
        {
            ["user"] = user.UserName ?? "?", ["days"] = r.DurationDays.ToString(),
        }, "/challenges", $"challenge:{challenge.Id}", ct);
        await realtime.ToUserAsync(other.Id, RealtimeEvents.Challenge, new { id = challenge.Id, status = challenge.Status.ToString() }, ct);
        return (await DtosAsync(me, [challenge], ct))[challenge.Id];
    }

    public async Task<ChallengeDto> AcceptAsync(Guid id, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetCompetitionAsync(ct)).Challenge;
        var c = await db.Challenges.FirstOrDefaultAsync(x => x.Id == id && (x.ChallengerId == me || x.OpponentId == me), ct)
            ?? throw new NotFoundException("Challenge not found");
        var now = clock.UtcNow;
        if (c.ExpireIfStale(now, s.ExpireHours))
        {
            await db.SaveChangesAsync(ct);
            throw new DomainException("This challenge has expired", "CHALLENGE_CLOSED");
        }
        if (await graph.BlockedEitherWayAsync(c.ChallengerId, c.OpponentId, ct)) throw new NotFoundException("Challenge not found");
        c.Accept(me, now);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(c.ChallengerId, NotificationTypes.Challenge, "challenge-accepted", new Dictionary<string, string>
        {
            ["user"] = user.UserName ?? "?", ["days"] = c.DurationDays.ToString(),
        }, "/challenges", $"challenge-accepted:{c.Id}", ct);
        await realtime.ToUserAsync(c.ChallengerId, RealtimeEvents.Challenge, new { id = c.Id, status = c.Status.ToString() }, ct);
        return (await DtosAsync(me, [c], ct))[c.Id];
    }

    public async Task<ChallengesDto> DeclineAsync(Guid id, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var c = await db.Challenges.FirstOrDefaultAsync(x => x.Id == id && (x.ChallengerId == me || x.OpponentId == me), ct)
            ?? throw new NotFoundException("Challenge not found");
        c.Decline(me, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await realtime.ToUserAsync(c.Other(me), RealtimeEvents.Challenge, new { id = c.Id, status = c.Status.ToString() }, ct);
        return await ListAsync(ct);
    }

    private async Task<Dictionary<Guid, ChallengeDto>> DtosAsync(Guid me, IReadOnlyList<Challenge> list, CancellationToken ct)
    {
        // Running challenges show live scores.
        foreach (var c in list.Where(c => c.Status == ChallengeStatus.Active)) await tracker.ScoreAsync(c, ct);
        var cards = await social.CardsAsync(me, list.SelectMany(c => new[] { c.ChallengerId, c.OpponentId }), ct);
        var exerciseIds = list.Where(c => c.ExerciseId != null).Select(c => c.ExerciseId!.Value).Distinct().ToList();
        var names = await db.Exercises.AsNoTracking().Where(e => exerciseIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.Name, ct);
        var map = new Dictionary<Guid, ChallengeDto>();
        foreach (var c in list)
        {
            if (!cards.TryGetValue(c.ChallengerId, out var from) || !cards.TryGetValue(c.OpponentId, out var to)) continue;
            LocalizedText? exercise = c.ExerciseId is { } e && names.TryGetValue(e, out var n) ? n : null;
            var other = c.Other(me);
            map[c.Id] = new ChallengeDto(c.Id, from, to, c.Metric, c.ExerciseId, exercise, c.DurationDays, c.Message, c.Status, c.CreatedAt, c.StartsAt,
                c.EndsAt, c.ScoreOf(me), c.ScoreOf(other), c.WinnerId, c.ChallengerId == me);
        }
        return map;
    }
}
