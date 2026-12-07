using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Progression;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Admin;

/// <summary>Stage 13 — loads what an <see cref="Audience"/> needs for a batch of users and applies it.</summary>
public interface IAudienceResolver
{
    Task<IReadOnlyDictionary<Guid, bool>> MatchAsync(Audience audience, IReadOnlyList<UserSummary> batch, CancellationToken ct = default);
}

public sealed class AudienceResolver(IAppDbContext db, ISystemSettingsService settings, IClock clock) : IAudienceResolver
{
    public async Task<IReadOnlyDictionary<Guid, bool>> MatchAsync(Audience audience, IReadOnlyList<UserSummary> batch, CancellationToken ct = default)
    {
        if (batch.Count == 0) return new Dictionary<Guid, bool>();
        if (audience.IsEveryone) return batch.ToDictionary(u => u.Id, _ => true);
        var ids = batch.Select(u => u.Id).ToList();
        var now = clock.UtcNow;

        var levels = new Dictionary<Guid, int>();
        if (audience.MinLevel is not null || audience.MaxLevel is not null)
        {
            var lb = (await settings.GetGameBalanceAsync(ct)).Leveling;
            var xp = await db.UserProgress.AsNoTracking().Where(p => ids.Contains(p.UserId)).Select(p => new { p.UserId, p.TotalXp }).ToListAsync(ct);
            foreach (var x in xp) levels[x.UserId] = Leveling.FromTotalXp(x.TotalXp, lb).Level;
        }
        var places = audience.SchoolId is not null || audience.CityId is not null
            ? await db.UserAffiliations.AsNoTracking().Where(a => ids.Contains(a.UserId))
                .Select(a => new { a.UserId, a.SchoolId, a.CityId }).ToDictionaryAsync(a => a.UserId, ct)
            : null;
        var seen = audience.ActiveWithinDays is not null
            ? await db.UserSessions.AsNoTracking().Where(s => ids.Contains(s.UserId)).GroupBy(s => s.UserId)
                .Select(g => new { g.Key, Last = g.Max(s => s.LastSeenAt) }).ToDictionaryAsync(x => x.Key, x => (DateTimeOffset?)x.Last, ct)
            : null;

        return batch.ToDictionary(u => u.Id, u =>
        {
            var place = places?.GetValueOrDefault(u.Id);
            var facts = new AudienceFacts(u.Id, levels.GetValueOrDefault(u.Id, 1), place?.SchoolId, place?.CityId, u.Language,
                seen?.GetValueOrDefault(u.Id), now);
            return audience.Matches(facts);
        });
    }
}
