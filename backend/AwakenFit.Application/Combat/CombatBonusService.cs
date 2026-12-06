using AwakenFit.Application.Common;
using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Combat;

/// <summary>What the hunter's class (A6), passive skills (A7) and title (A9) add to stats and derived values.</summary>
public sealed record CombatBonuses(
    string Rank,
    string? ClassKey,
    string? Title,
    IReadOnlyDictionary<string, int> ClassStats,
    IReadOnlyDictionary<string, int> TitleStats,
    IReadOnlyDictionary<string, double> Bonuses)
{
    public static CombatBonuses None { get; } = new("E", null, null, new Dictionary<string, int>(), new Dictionary<string, int>(),
        new Dictionary<string, double>());
}

/// <summary>Combat content as dictionaries by key.</summary>
public sealed record CombatCatalog(
    IReadOnlyDictionary<string, MonsterSpec> Monsters,
    IReadOnlyDictionary<string, GateSpec> Gates,
    IReadOnlyDictionary<string, BossSpec> Bosses,
    IReadOnlyDictionary<string, ClassSpec> Classes,
    IReadOnlyDictionary<string, SkillSpec> Skills,
    IReadOnlyDictionary<string, TitleSpec> Titles,
    IReadOnlyDictionary<string, EventSpec> Events,
    IReadOnlyList<string> GateOrder,
    IReadOnlyList<(string Key, int Weight)> BossPool,
    IReadOnlyList<(string Key, int Weight)> EventPool);

public interface ICombatBonusService
{
    Task<CombatBonuses> ReadAsync(Guid userId, CancellationToken ct = default);
    Task<CombatCatalog> CatalogAsync(CancellationToken ct = default);
}

public sealed class CombatBonusService(IAppDbContext db, IContentService content) : ICombatBonusService
{
    public async Task<CombatCatalog> CatalogAsync(CancellationToken ct = default)
    {
        async Task<IReadOnlyList<Content<T>>> All<T>(string type) where T : class => await content.ActiveAsync<T>(type, ct);
        var gates = await All<GateSpec>(ContentTypes.Gate);
        var bosses = await All<BossSpec>(ContentTypes.Boss);
        var events = await All<EventSpec>(ContentTypes.Event);
        return new CombatCatalog(
            (await All<MonsterSpec>(ContentTypes.Monster)).ToDictionary(c => c.Key, c => c.Spec),
            gates.ToDictionary(c => c.Key, c => c.Spec),
            bosses.ToDictionary(c => c.Key, c => c.Spec),
            (await All<ClassSpec>(ContentTypes.Class)).ToDictionary(c => c.Key, c => c.Spec),
            (await All<SkillSpec>(ContentTypes.Skill)).ToDictionary(c => c.Key, c => c.Spec),
            (await All<TitleSpec>(ContentTypes.Title)).ToDictionary(c => c.Key, c => c.Spec),
            events.ToDictionary(c => c.Key, c => c.Spec),
            gates.OrderBy(g => HunterRanks.Index(g.Spec.Rank)).ThenBy(g => g.Spec.MinLevel).ThenBy(g => g.SortOrder).Select(g => g.Key).ToList(),
            bosses.Select(b => (b.Key, b.Spec.Weight)).ToList(),
            events.Select(e => (e.Key, e.Spec.Weight)).ToList());
    }

    public async Task<CombatBonuses> ReadAsync(Guid userId, CancellationToken ct = default)
    {
        var state = await db.UserCombats.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId, ct);
        if (state is null) return CombatBonuses.None;
        var classes = (await content.ActiveAsync<ClassSpec>(ContentTypes.Class, ct)).ToDictionary(c => c.Key, c => c.Spec);
        var skills = (await content.ActiveAsync<SkillSpec>(ContentTypes.Skill, ct)).ToDictionary(c => c.Key, c => c.Spec);
        var titles = (await content.ActiveAsync<TitleSpec>(ContentTypes.Title, ct)).ToDictionary(c => c.Key, c => c.Spec);

        var classStats = new Dictionary<string, int>();
        var bonuses = new Dictionary<string, double>();
        void AddStats(Dictionary<string, int> into, IReadOnlyDictionary<string, int> stats)
        {
            foreach (var (k, v) in stats)
            {
                var code = Domain.Progression.StatMap.Code(k);
                into[code] = (into.TryGetValue(code, out var x) ? x : 0) + v;
            }
        }
        void AddBonuses(IReadOnlyDictionary<string, double> add)
        {
            foreach (var (k, v) in add) bonuses[k] = Math.Round((bonuses.TryGetValue(k, out var x) ? x : 0) + v, 2);
        }

        var classKey = state.ClassKey is { } ck && classes.ContainsKey(ck) ? ck : null;
        if (classKey is not null)
        {
            AddStats(classStats, classes[classKey].Stats);
            AddBonuses(classes[classKey].Bonuses);
        }
        var passives = SkillRules.Passives(state.Skills, skills, classKey);
        AddStats(classStats, passives.Stats);
        AddBonuses(passives.Bonuses);

        var titleStats = new Dictionary<string, int>();
        var title = state.Title is { } tk && titles.ContainsKey(tk) ? tk : null;
        if (title is not null)
        {
            AddStats(titleStats, titles[title].Stats);
            AddBonuses(titles[title].Bonuses);
        }
        return new CombatBonuses(state.Rank, classKey, title, classStats, titleStats, bonuses);
    }
}
