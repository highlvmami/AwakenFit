using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Seasons;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Persistence.Seed;

/// <summary>
/// Stage 12 starter content: when no season exists yet, a 90-day first season with a 30-tier free pass and a two-week opening
/// event start on the day of the first start-up. Later seasons and events are planned in Admin → Sezonlar.
/// </summary>
public static class SeasonSeed
{
    public const string FirstSeason = "season-1";
    public const string FirstEvent = "first-gate";

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Seasons.AnyAsync(ct)) return;
        var now = DateTimeOffset.UtcNow;
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);

        var season = Season.Create(FirstSeason, now);
        season.Update(new LocalizedText("Uyanış Sezonu", "Season of Awakening"),
            new LocalizedText("İlk sezon: antrenman yap, kademeleri aç, ödülleri topla. Hepsi ücretsiz.",
                "The first season: train, unlock tiers, collect rewards. All free."),
            "🌌", "#38bdf8", today, today.AddDays(90), 1000, Tiers(), new Reward { Gold = 150 });
        db.Seasons.Add(season);

        var ev = SeasonEvent.Create(FirstEvent, now);
        ev.Update(season.Id, new LocalizedText("İlk Kapı Açıldı", "The First Gate Opens"),
            new LocalizedText("Açılış etkinliği: görevleri bitir, İlk Kapı çerçevesini ve arka planını kazan. Antrenman XP'si ×1,1.",
                "Opening event: finish the quests to earn the First Gate frame and background. Workout XP ×1.1."),
            "🚪", "#a855f7", today, today.AddDays(14), 1.1,
            [
                new EventQuestSpec { Key = "gate-workouts", Name = new LocalizedText("Kapıdan geç", "Step through"), Icon = "🏋️",
                    Metric = EventQuestMetric.Workouts, Target = 5, Reward = new Reward { Xp = 150, Gold = 200 } },
                new EventQuestSpec { Key = "gate-days", Name = new LocalizedText("Yedi gün, yedi kapı", "Seven days, seven gates"), Icon = "📅",
                    Metric = EventQuestMetric.ActiveDays, Target = 7, Reward = new Reward { Xp = 300, Diamonds = 15, Stats = new() { ["WIL"] = 3 } } },
                new EventQuestSpec { Key = "gate-pushups", Name = new LocalizedText("Yüz şınav", "A hundred push-ups"), Icon = "💪",
                    Metric = EventQuestMetric.ExerciseReps, ExerciseKey = "push-up", Target = 100, Reward = new Reward { Xp = 120, Stats = new() { ["STR"] = 2 } } },
            ]);
        db.SeasonEvents.Add(ev);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>30 tiers: gold every tier, diamonds every fifth, bonus points at 10/20/30, cosmetics at 15 and 30.</summary>
    private static List<SeasonPassTier> Tiers() => Enumerable.Range(1, 30).Select(t => new SeasonPassTier
    {
        Tier = t,
        Reward = new Reward
        {
            Gold = 100 + t * 10,
            Diamonds = t % 5 == 0 ? 10 : 0,
            BonusPoints = t % 10 == 0 ? 1 : 0,
            Items = t switch
            {
                15 => new() { ["cos-white-hood"] = 1 },
                30 => new() { ["cos-golden-blade"] = 1 },
                _ => new(),
            },
        },
    }).ToList();
}
