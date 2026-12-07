using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

public interface IWorldBossService
{
    /// <summary>The running boss, else the next one, else the one that ended in the last few days.</summary>
    Task<WorldBossDto?> CurrentAsync(CancellationToken ct = default);
    Task<IReadOnlyList<WorldBossDto>> AdminListAsync(CancellationToken ct = default);
    Task<WorldBossDto> CreateAsync(CreateWorldBossRequest request, CancellationToken ct = default);
    Task<WorldBossDto> CancelAsync(Guid id, CancellationToken ct = default);
}

/// <summary>J7 — server-wide bosses. Admins schedule them; every counted workout in the window is shared damage.</summary>
public sealed class WorldBossService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    ISocialService social,
    IAuditService audit,
    ICompetitionTracker tracker) : IWorldBossService
{
    public const int TopShown = 10;
    public const int RecentDays = 3;

    public async Task<WorldBossDto?> CurrentAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var now = clock.UtcNow;
        var boss = await db.WorldBosses.AsNoTracking().Where(b => b.Status == BossFightStatus.Active && b.StartsAt <= now).OrderBy(b => b.EndsAt)
                       .FirstOrDefaultAsync(ct)
                   ?? await db.WorldBosses.AsNoTracking().Where(b => b.Status == BossFightStatus.Active).OrderBy(b => b.StartsAt).FirstOrDefaultAsync(ct)
                   ?? await db.WorldBosses.AsNoTracking().Where(b => b.FinishedAt >= now.AddDays(-RecentDays)).OrderByDescending(b => b.FinishedAt)
                       .FirstOrDefaultAsync(ct);
        return boss is null ? null : await DtoAsync(boss, me, ct);
    }

    public async Task<IReadOnlyList<WorldBossDto>> AdminListAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var list = await db.WorldBosses.AsNoTracking().OrderByDescending(b => b.StartsAt).Take(20).ToListAsync(ct);
        var result = new List<WorldBossDto>();
        foreach (var b in list) result.Add(await DtoAsync(b, me, ct));
        return result;
    }

    public async Task<WorldBossDto> CreateAsync(CreateWorldBossRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetCompetitionAsync(ct);
        var now = clock.UtcNow;
        var starts = r.StartsAt is { } st && st > now ? st : now;
        if (await db.WorldBosses.AnyAsync(b => b.Status == BossFightStatus.Active && b.StartsAt < r.EndsAt && b.EndsAt > starts, ct))
            throw new DomainException("Another world boss is scheduled in this window", "WORLD_BOSS_OVERLAP");
        var damage = r.DamagePerXp ?? s.WorldBoss.DamagePerXp;
        if (damage is <= 0 or > 1000) throw new DomainException("Damage per XP must be 0-1000", "WORLD_BOSS_INVALID");
        var boss = WorldBoss.Create(r.Name, r.Description ?? new LocalizedText(""), r.Icon ?? "🌋", r.MaxHp, damage, starts, r.EndsAt, now);
        db.WorldBosses.Add(boss);
        audit.Record(AuditActions.WorldBossCreated, nameof(WorldBoss), boss.Id.ToString(), null,
            new { name = boss.Name.Tr, boss.MaxHp, boss.StartsAt, boss.EndsAt, boss.DamagePerXp });
        await db.SaveChangesAsync(ct);
        // A boss that starts now is announced right away (the background job announces scheduled ones).
        if (boss.StartsAt <= now) await tracker.RunDueAsync(ct);
        return await DtoAsync(await db.WorldBosses.AsNoTracking().FirstAsync(b => b.Id == boss.Id, ct), me, ct);
    }

    public async Task<WorldBossDto> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var boss = await db.WorldBosses.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new NotFoundException("World boss not found");
        var before = boss.Status;
        boss.Cancel(clock.UtcNow);
        audit.Record(AuditActions.WorldBossCancelled, nameof(WorldBoss), boss.Id.ToString(), new { status = before }, new { status = boss.Status });
        await db.SaveChangesAsync(ct);
        // Whoever already fought gets the participation reward.
        await tracker.RunDueAsync(ct);
        return await DtoAsync(await db.WorldBosses.AsNoTracking().FirstAsync(b => b.Id == id, ct), me, ct);
    }

    private async Task<WorldBossDto> DtoAsync(WorldBoss b, Guid me, CancellationToken ct)
    {
        var s = (await settings.GetCompetitionAsync(ct)).WorldBoss;
        var rows = await db.WorldBossContributions.AsNoTracking().Where(c => c.BossId == b.Id && c.Damage > 0).ToListAsync(ct);
        var order = RaidRules.Top(rows.Select(r => (r.UserId, r.Damage, r.UpdatedAt)), rows.Count);
        var top = order.Take(TopShown).ToList();
        var cards = await social.CardsAsync(me, top, ct);
        var mine = rows.FirstOrDefault(r => r.UserId == me);
        var index = order.ToList().IndexOf(me);
        return new WorldBossDto(b.Id, b.Name, b.Description, b.Icon, b.MaxHp, b.Hp, b.Damage, b.StartsAt, b.EndsAt, b.Status, rows.Count,
            mine?.Damage ?? 0, index >= 0 ? index + 1 : null,
            top.Where(cards.ContainsKey).Select(u =>
            {
                var r = rows.First(x => x.UserId == u);
                return new RaidContributorDto(cards[u], r.Damage, r.Workouts);
            }).ToList(),
            s.ParticipationReward, s.TopReward, s.VictoryReward, s.TopCount);
    }
}
