using System.Text.Json;
using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Persistence.Seed;

/// <summary>
/// Starter Stage 4 content (spec §6). Only missing keys are added, so admin edits are never overwritten.
/// Everything here can be changed in Admin → Content.
/// </summary>
public static class MotivationSeed
{
    private static LocalizedText T(string tr, string en) => new(tr, en);
    private static Reward R(long xp, long gold = 0, long diamonds = 0, string? stat = null, double amount = 0, int points = 0) => new()
    {
        Xp = xp, Gold = gold, Diamonds = diamonds, BonusPoints = points,
        Stats = stat is null ? new() : new() { [stat] = amount },
    };

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var sports = await db.Sports.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Id, ct);
        var exercises = await db.Exercises.AsNoTracking().ToDictionaryAsync(e => e.Key, e => e.Id, ct);
        Guid? S(string key) => sports.TryGetValue(key, out var id) ? id : null;
        Guid? E(string key) => exercises.TryGetValue(key, out var id) ? id : null;
        var existing = (await db.ContentDefinitions.AsNoTracking().Select(c => c.Type + "|" + c.Key).ToListAsync(ct)).ToHashSet();
        // Starter entries changed after release. They are rewritten only while no admin has edited them (UpdatedAt == CreatedAt).
        var revised = await db.ContentDefinitions
            .Where(c => c.Type == ContentTypes.Quest && (c.Key == "daily-push-ups" || c.Key == "daily-pull-ups") && c.UpdatedAt == c.CreatedAt)
            .ToDictionaryAsync(c => c.Type + "|" + c.Key, ct);
        var order = 0;
        void Add(string type, string key, object spec, bool isActive = true)
        {
            order++;
            var json = ContentService.Validate(type, JsonSerializer.SerializeToNode(spec, spec.GetType(), ContentService.Json));
            if (revised.TryGetValue(type + "|" + key, out var row))
            {
                if (row.Json != json || row.IsActive != isActive)
                    row.Update(json, isActive, row.SortOrder, row.CreatedAt);
                return;
            }
            if (existing.Contains(type + "|" + key)) return;
            db.ContentDefinitions.Add(ContentDefinition.Create(type, key, json, isActive, order, DateTimeOffset.UtcNow));
        }

        // ---------------------------------------------------------------- daily quests (H10 scales the targets)
        QuestSpec Daily(string tr, string en, string dtr, string den, string icon, QuestMetric m, double target, double perLevel, Reward reward,
            MetricFilter? filter = null, double min = 1, double max = 100_000, int minLevel = 1, int weight = 10) => new()
        {
            Name = T(tr, en), Description = T(dtr, den), Icon = icon, Kind = QuestKind.Daily, Metric = m, BaseTarget = target, TargetPerLevel = perLevel,
            MinTarget = min, MaxTarget = max, Reward = reward, Filter = filter ?? new(), MinLevel = minLevel, Weight = weight,
        };
        Add(ContentTypes.Quest, "daily-train", Daily("Günlük antrenman", "Daily training", "Bugün bir antrenman kaydet.", "Log one workout today.",
            "⚔️", QuestMetric.Workouts, 1, 0, R(30, 20), weight: 20));
        Add(ContentTypes.Quest, "daily-minutes", Daily("Aktif dakikalar", "Active minutes", "Bugün toplam bu kadar dakika hareket et.",
            "Move for this many minutes in total today.", "⏱️", QuestMetric.Minutes, 20, 0.03, R(40, 25), max: 120, weight: 15));
        Add(ContentTypes.Quest, "daily-routines", Daily("Isın ve soğu", "Warm up and cool down", "Isınma ve soğuma rutinlerini yap.",
            "Do your warm-up and cool-down routines.", "🧘", QuestMetric.Routines, 2, 0, R(25, 15, stat: "FLX", amount: 0.5), min: 2, max: 2));
        // Push-ups need no equipment, so they are offered to everyone and picked more often.
        if (E("push-up") is { } pushUp)
            Add(ContentTypes.Quest, "daily-push-ups", Daily("Şınav", "Push-ups", "Bugün toplam şınav tekrarı.", "Total push-up reps today.", "💪",
                QuestMetric.Reps, 20, 0.04, R(40, 25, stat: "STR", amount: 1), new() { ExerciseId = pushUp }, min: 5, max: 200, weight: 25)
                with { AlwaysOffered = true });
        if (E("bodyweight-squat") is { } squat)
            Add(ContentTypes.Quest, "daily-squats", Daily("Squat", "Squats", "Bugün toplam squat tekrarı.", "Total squat reps today.", "🦵",
                QuestMetric.Reps, 30, 0.04, R(40, 25, stat: "STR", amount: 1), new() { ExerciseId = squat }, min: 10, max: 300));
        // Off by default: a pull-up bar is not something every hunter has. Admin can switch it on.
        if (E("pull-up") is { } pullUp)
            Add(ContentTypes.Quest, "daily-pull-ups", Daily("Barfiks", "Pull-ups", "Bugün toplam barfiks tekrarı.", "Total pull-up reps today.", "🧗",
                QuestMetric.Reps, 8, 0.04, R(45, 30, stat: "STR", amount: 1), new() { ExerciseId = pullUp }, min: 3, max: 100), isActive: false);
        if (S("running") is { } running)
            Add(ContentTypes.Quest, "daily-run", Daily("Koşu", "Run", "Bugün bu mesafeyi koş.", "Run this distance today.", "🏃",
                QuestMetric.DistanceKm, 2, 0.03, R(45, 30, stat: "END", amount: 1), new() { SportId = running }, min: 1, max: 21));
        if (S("cycling") is { } cycling)
            Add(ContentTypes.Quest, "daily-ride", Daily("Pedal", "Ride", "Bugün bu mesafeyi bisikletle git.", "Ride this distance today.", "🚴",
                QuestMetric.DistanceKm, 5, 0.03, R(40, 25, stat: "END", amount: 1), new() { SportId = cycling }, min: 2, max: 80));
        Add(ContentTypes.Quest, "daily-mobility", Daily("Esneklik", "Mobility", "Bugün esneme, yoga veya mobilite yap.", "Stretch, do yoga or mobility today.",
            "🧘", QuestMetric.Minutes, 10, 0.02, R(35, 20, stat: "FLX", amount: 1), new() { Category = SportCategory.Mobility }, min: 5, max: 60));
        Add(ContentTypes.Quest, "daily-volume", Daily("Demir hacmi", "Iron volume", "Bugün toplam kaldırılan ağırlık (kg).", "Total weight lifted today (kg).",
            "🏋️", QuestMetric.VolumeKg, 1500, 0.05, R(45, 30, stat: "STR", amount: 1), new() { Category = SportCategory.Strength }, min: 500, max: 30_000));
        Add(ContentTypes.Quest, "daily-sets", Daily("Setler", "Sets", "Bugün tamamlanan çalışma seti.", "Working sets completed today.", "📋",
            QuestMetric.Sets, 10, 0.03, R(35, 20), new() { Category = SportCategory.Strength }, min: 4, max: 40));
        Add(ContentTypes.Quest, "daily-core", Daily("Karın", "Core", "Bugün karın kaslarına set.", "Sets for your abs today.", "🎯",
            QuestMetric.Sets, 3, 0.02, R(30, 20, stat: "END", amount: 0.5), new() { Muscle = "abs" }, min: 2, max: 15));
        Add(ContentTypes.Quest, "daily-cardio", Daily("Kardiyo", "Cardio", "Bugün kardiyo dakikası.", "Cardio minutes today.", "❤️",
            QuestMetric.Minutes, 20, 0.03, R(40, 25, stat: "END", amount: 1), new() { Category = SportCategory.Cardio }, min: 10, max: 120));

        // ---------------------------------------------------------------- weekly quests
        QuestSpec Weekly(string tr, string en, string dtr, string den, string icon, QuestMetric m, double target, double perLevel, Reward reward,
            MetricFilter? filter = null, double min = 1, double max = 100_000) => new()
        {
            Name = T(tr, en), Description = T(dtr, den), Icon = icon, Kind = QuestKind.Weekly, Metric = m, BaseTarget = target, TargetPerLevel = perLevel,
            MinTarget = min, MaxTarget = max, Reward = reward, Filter = filter ?? new(),
        };
        Add(ContentTypes.Quest, "weekly-workouts", Weekly("Haftalık mesai", "Weekly grind", "Bu hafta bu kadar antrenman yap.", "Do this many workouts this week.",
            "🗓️", QuestMetric.Workouts, 3, 0.02, R(150, 100, 1), min: 2, max: 7));
        Add(ContentTypes.Quest, "weekly-minutes", Weekly("Haftalık dakika", "Weekly minutes", "Bu hafta toplam aktif dakika.", "Total active minutes this week.",
            "⏳", QuestMetric.Minutes, 120, 0.03, R(150, 100, 1), min: 60, max: 600));
        Add(ContentTypes.Quest, "weekly-days", Weekly("Düzen", "Consistency", "Bu hafta bu kadar farklı günde antrenman yap.", "Train on this many different days.",
            "📆", QuestMetric.ActiveDays, 3, 0.01, R(150, 100, 1, "WIL", 2), min: 2, max: 6));
        Add(ContentTypes.Quest, "weekly-variety", Weekly("Çeşitlilik", "Variety", "Bu hafta farklı spor dalları dene.", "Try different sports this week.",
            "🔀", QuestMetric.DistinctSports, 2, 0, R(120, 80, 1, "AGI", 1), min: 2, max: 4));
        Add(ContentTypes.Quest, "weekly-distance", Weekly("Haftalık mesafe", "Weekly distance", "Bu hafta kardiyoyla bu mesafeyi tamamla.", "Cover this distance with cardio.",
            "🗺️", QuestMetric.DistanceKm, 10, 0.03, R(150, 100, 1, "END", 2), new() { Category = SportCategory.Cardio }, min: 5, max: 150));
        Add(ContentTypes.Quest, "weekly-volume", Weekly("Haftalık hacim", "Weekly volume", "Bu hafta toplam kaldırılan ağırlık (kg).", "Total weight lifted this week (kg).",
            "🏗️", QuestMetric.VolumeKg, 8000, 0.05, R(150, 100, 1, "STR", 2), new() { Category = SportCategory.Strength }, min: 2000, max: 150_000));

        // ---------------------------------------------------------------- hidden quests (A10)
        QuestSpec Hidden(string tr, string en, string htr, string hen, string icon, QuestMetric m, double target, QuestWindow w, Reward reward, MetricFilter? f = null) => new()
        {
            Name = T(tr, en), Description = T("Gizli görev tamamlandı.", "Hidden quest cleared."), Hint = T(htr, hen), Icon = icon, Kind = QuestKind.Hidden,
            Metric = m, BaseTarget = target, Window = w, Reward = reward, Filter = f ?? new(),
        };
        Add(ContentTypes.Quest, "hidden-dawn", Hidden("Güneşten önce", "Before the sun", "Şehir uyurken bazı avcılar çoktan yoldadır.",
            "While the city sleeps, some hunters are already out.", "🌅", QuestMetric.DawnWorkouts, 1, QuestWindow.Day, R(60, 40, 0, "WIL", 2)));
        Add(ContentTypes.Quest, "hidden-midnight", Hidden("Gece vardiyası", "Night shift", "Gün bitti sanılan saatte...", "When the day seems over...",
            "🌙", QuestMetric.NightWorkouts, 1, QuestWindow.Day, R(60, 40, 0, "WIL", 2)));
        Add(ContentTypes.Quest, "hidden-triple", Hidden("Üç yol", "Three paths", "Bir günde birden fazla yolda yürü.", "Walk more than one path in a single day.",
            "🔱", QuestMetric.DistinctSports, 3, QuestWindow.Day, R(100, 80, 2, "AGI", 2)));
        Add(ContentTypes.Quest, "hidden-long-day", Hidden("Uzun gün", "The long day", "Bazı günler hiç bitmez.", "Some days never end.",
            "🕰️", QuestMetric.Minutes, 120, QuestWindow.Day, R(100, 60, 1, "END", 2)));
        if (E("push-up") is { } pu)
            Add(ContentTypes.Quest, "hidden-hundred", Hidden("Yüzlük", "The hundred", "Yere yüz kez eğil.", "Bow to the ground a hundred times.",
                "💯", QuestMetric.Reps, 100, QuestWindow.Day, R(120, 80, 2, "STR", 3), new() { ExerciseId = pu }));
        Add(ContentTypes.Quest, "hidden-loyal", Hidden("Sadakat", "Loyalty", "Haftanın neredeyse her günü...", "Almost every day of the week...",
            "🛡️", QuestMetric.ActiveDays, 6, QuestWindow.Week, R(150, 100, 3, "WIL", 4)));
        Add(ContentTypes.Quest, "hidden-escape", Hidden("Zincirleri kır", "Break the chains", "Ceza bir son değil, bir başlangıçtır.",
            "A penalty is not an end, it is a beginning.", "⛓️", QuestMetric.PenaltiesCleared, 1, QuestWindow.AllTime, R(80, 50, 1, "WIL", 3)));

        // ---------------------------------------------------------------- achievements (H6, I12)
        AchievementSpec A(string tr, string en, string dtr, string den, string icon, string cat, QuestMetric m, double b, double s, double g,
            MetricFilter? f = null, bool secret = false) => new()
        {
            Name = T(tr, en), Description = T(dtr, den), Icon = icon, Category = cat, Metric = m, Filter = f ?? new(), Secret = secret,
            Tiers =
            [
                new() { Tier = BadgeTier.Bronze, Threshold = b, Reward = R(50, 50) },
                new() { Tier = BadgeTier.Silver, Threshold = s, Reward = R(200, 150, 2) },
                new() { Tier = BadgeTier.Gold, Threshold = g, Reward = R(600, 400, 10, points: 1) },
            ],
        };
        Add(ContentTypes.Achievement, "hunters-path", A("Avcının Yolu", "Hunter's Path", "Toplam antrenman sayısı.", "Total workouts.", "⚔️", "training",
            QuestMetric.Workouts, 10, 50, 200));
        if (E("push-up") is { } p2)
            Add(ContentTypes.Achievement, "push-up-king", A("Şınav Kralı", "Push-up King", "Toplam şınav tekrarı.", "Total push-up reps.", "👑", "training",
                QuestMetric.Reps, 100, 1000, 5000, new() { ExerciseId = p2 }));
        if (S("running") is { } r2)
            Add(ContentTypes.Achievement, "road-runner", A("Yol Koşucusu", "Road Runner", "Toplam koşu mesafesi (km).", "Total running distance (km).", "🏃", "training",
                QuestMetric.DistanceKm, 10, 100, 500, new() { SportId = r2 }));
        Add(ContentTypes.Achievement, "iron-eater", A("Demir Yiyen", "Iron Eater", "Toplam kaldırılan ağırlık (kg).", "Total weight lifted (kg).", "🏋️", "training",
            QuestMetric.VolumeKg, 10_000, 100_000, 1_000_000));
        Add(ContentTypes.Achievement, "sweat", A("Ter Dökücü", "Sweat Maker", "Toplam aktif dakika.", "Total active minutes.", "💧", "training",
            QuestMetric.Minutes, 600, 3000, 12_000));
        Add(ContentTypes.Achievement, "unbreakable", A("Kırılmaz İrade", "Unbreakable Will", "En uzun seri (gün).", "Longest streak (days).", "🔥", "streak",
            QuestMetric.LongestStreak, 7, 30, 100));
        Add(ContentTypes.Achievement, "dawn-hunter", A("Şafak Avcısı", "Dawn Hunter", "06:00'dan önce yapılan antrenmanlar.", "Workouts before 06:00.", "🌅", "time",
            QuestMetric.DawnWorkouts, 1, 10, 50));
        Add(ContentTypes.Achievement, "night-hunter", A("Gece Avcısı", "Night Hunter", "23:00'ten sonra yapılan antrenmanlar.", "Workouts after 23:00.", "🌙", "time",
            QuestMetric.NightWorkouts, 1, 10, 50));
        Add(ContentTypes.Achievement, "record-breaker", A("Rekor Kırıcı", "Record Breaker", "Kırılan kişisel rekorlar.", "Personal records broken.", "🏆", "training",
            QuestMetric.Records, 5, 25, 100));
        Add(ContentTypes.Achievement, "awakening", A("Uyanış Yolu", "Path of Awakening", "Ulaşılan seviye.", "Level reached.", "✨", "progress",
            QuestMetric.Level, 5, 10, 20));
        Add(ContentTypes.Achievement, "all-rounder", A("Çok Yönlü", "All-Rounder", "Denenen farklı spor dalı.", "Different sports tried.", "🧭", "training",
            QuestMetric.DistinctSports, 3, 5, 8));
        Add(ContentTypes.Achievement, "quest-taker", A("Görev Adamı", "Quest Taker", "Tamamlanan görevler.", "Quests completed.", "📜", "quests",
            QuestMetric.QuestsCompleted, 10, 50, 200));
        Add(ContentTypes.Achievement, "hybrid", A("Hibrit Avcı", "Hybrid Hunter", "Yapılan kombolar.", "Combos done.", "🔗", "quests",
            QuestMetric.CombosDone, 1, 10, 50));
        Add(ContentTypes.Achievement, "dungeon-escape", A("Zindandan Kaçış", "Dungeon Escape", "Temizlenen ceza zindanları.", "Penalty dungeons cleared.", "⛓️", "quests",
            QuestMetric.PenaltiesCleared, 1, 5, 20, secret: true));
        if (E("pull-up") is { } p3)
            Add(ContentTypes.Achievement, "bar-master", A("Bar Ustası", "Bar Master", "Tek sette en çok barfiks.", "Most pull-ups in one set.", "🧗", "training",
                QuestMetric.BestSetReps, 5, 10, 20, new() { ExerciseId = p3 }));

        // Stage 15 achievements
        Add(ContentTypes.Achievement, "set-machine", A("Set Makinesi", "Set Machine", "Toplam tamamlanan set.", "Total sets completed.", "🔁", "training",
            QuestMetric.Sets, 50, 500, 3000));
        Add(ContentTypes.Achievement, "warm-blooded", A("Hazırlıklı Avcı", "Prepared Hunter", "Isınma ve soğuma rutinleri.", "Warm-ups and cool-downs done.", "🧘", "training",
            QuestMetric.Routines, 10, 50, 200));
        Add(ContentTypes.Achievement, "xp-collector", A("XP Toplayıcı", "XP Collector", "Toplam kazanılan XP.", "Total XP earned.", "💠", "progress",
            QuestMetric.Xp, 2000, 20_000, 100_000));
        Add(ContentTypes.Achievement, "long-hauler", A("Uzun Yol", "Long Hauler", "Tek antrenmanda en uzun mesafe (km).", "Longest distance in one workout (km).", "🛣️", "training",
            QuestMetric.BestDistanceKm, 5, 10, 21));
        Add(ContentTypes.Achievement, "heavy-lifter", A("Ağır Kaldırıcı", "Heavy Lifter", "Kaldırdığın en ağır set (kg).", "Heaviest working set (kg).", "🏗️", "training",
            QuestMetric.BestWeightKg, 60, 100, 160));
        Add(ContentTypes.Achievement, "regular", A("Düzenli Avcı", "Regular Hunter", "Antrenman yapılan gün sayısı.", "Days you trained.", "📅", "streak",
            QuestMetric.ActiveDays, 7, 40, 150));
        Add(ContentTypes.Achievement, "on-fire", A("Alev Aldı", "On Fire", "Şu anki seri (gün).", "Current streak (days).", "🔥", "streak",
            QuestMetric.CurrentStreak, 3, 14, 60));
        if (E("bodyweight-squat") is { } sq)
            Add(ContentTypes.Achievement, "leg-day", A("Bacak Günü Ustası", "Leg Day Master", "Toplam squat tekrarı.", "Total squat reps.", "🦵", "training",
                QuestMetric.Reps, 200, 2000, 10_000, new() { ExerciseId = sq }));
        if (S("cycling") is { } cy)
            Add(ContentTypes.Achievement, "pedal-power", A("Pedal Gücü", "Pedal Power", "Toplam bisiklet mesafesi (km).", "Total cycling distance (km).", "🚴", "training",
                QuestMetric.DistanceKm, 20, 200, 1000, new() { SportId = cy }));
        if (S("hali-saha") is { } hs)
            Add(ContentTypes.Achievement, "pitch-legend", A("Saha Efsanesi", "Pitch Legend", "Halı saha antrenmanları.", "Pitch matches played.", "⚽", "training",
                QuestMetric.Workouts, 3, 15, 60, new() { SportId = hs }));
        Add(ContentTypes.Achievement, "marathon-minutes", A("Maraton Ruhu", "Marathon Spirit", "Toplam aktif dakika (uzun vade).", "Total active minutes (long run).", "⏱️", "time",
            QuestMetric.Minutes, 30_000, 60_000, 120_000, secret: true));

        // ---------------------------------------------------------------- chains (H8)
        ChainSpec Chain(string tr, string en, string dtr, string den, string icon, QuestMetric m, MetricFilter f, (string Tr, string En, double Target)[] steps,
            int minLevel = 1) => new()
        {
            Name = T(tr, en), Description = T(dtr, den), Icon = icon, MinLevel = minLevel,
            Steps = steps.Select((s, i) => new ChainStep
            {
                Name = T(s.Tr, s.En), Metric = m, Filter = f, Target = s.Target,
                Reward = R(80 * (i + 1) * (i + 1), 50 * (i + 1) * (i + 1), i, i == steps.Length - 1 ? null : null, 0, i == steps.Length - 1 ? 2 : 0),
            }).ToList(),
        };
        if (S("running") is { } r3)
            Add(ContentTypes.Chain, "runners-road", Chain("Koşucu Yolu", "Runner's Road", "Tek koşuda gittikçe uzayan mesafeler.", "Longer and longer single runs.",
                "🏃", QuestMetric.BestDistanceKm, new() { SportId = r3 },
                [("İlk kilometre", "First kilometre", 1), ("5K", "5K", 5), ("10K", "10K", 10), ("Yarı maraton", "Half marathon", 21.1)]));
        if (E("pull-up") is { } p4)
            Add(ContentTypes.Chain, "pull-up-path", Chain("Barfiks Yolu", "Pull-up Path", "Tek sette barfiks sayını artır.", "Raise your pull-ups in one set.",
                "🧗", QuestMetric.BestSetReps, new() { ExerciseId = p4 },
                [("İlk barfiks", "First pull-up", 1), ("5 barfiks", "5 pull-ups", 5), ("10 barfiks", "10 pull-ups", 10), ("20 barfiks", "20 pull-ups", 20)]));
        if (E("push-up") is { } p5)
            Add(ContentTypes.Chain, "push-up-path", Chain("Şınav Yolu", "Push-up Path", "Tek sette şınav sayını artır.", "Raise your push-ups in one set.",
                "💪", QuestMetric.BestSetReps, new() { ExerciseId = p5 },
                [("10 şınav", "10 push-ups", 10), ("25 şınav", "25 push-ups", 25), ("50 şınav", "50 push-ups", 50), ("100 şınav", "100 push-ups", 100)]));
        if (S("cycling") is { } c3)
            Add(ContentTypes.Chain, "rider-road", Chain("Pedal Yolu", "Rider's Road", "Tek sürüşte uzun mesafeler.", "Long single rides.",
                "🚴", QuestMetric.BestDistanceKm, new() { SportId = c3 },
                [("10 km", "10 km", 10), ("25 km", "25 km", 25), ("50 km", "50 km", 50), ("100 km", "100 km", 100)]));
        if (S("hali-saha") is { } h3)
            Add(ContentTypes.Chain, "pitch-legend", Chain("Saha Efsanesi", "Pitch Legend", "Halı saha maçları.", "Five-a-side matches.",
                "⚽", QuestMetric.Workouts, new() { SportId = h3 },
                [("İlk maç", "First match", 1), ("5 maç", "5 matches", 5), ("20 maç", "20 matches", 20), ("50 maç", "50 matches", 50)]));

        // ---------------------------------------------------------------- combos (J1)
        Add(ContentTypes.Combo, "hybrid-hunter", new ComboSpec
        {
            Name = T("Hibrit Avcı", "Hybrid Hunter"), Description = T("Aynı gün iki farklı spor.", "Two different sports on the same day."),
            Icon = "🔗", MinDistinctSports = 2, Reward = R(40, 30, 0, "AGI", 1),
        });
        Add(ContentTypes.Combo, "strength-cardio", new ComboSpec
        {
            Name = T("Güç ve Nefes", "Iron and Breath"), Description = T("Aynı gün güç ve kardiyo.", "Strength and cardio on the same day."),
            Icon = "⚡", MinDistinctSports = 2, RequiredCategories = [SportCategory.Strength, SportCategory.Cardio], Reward = R(50, 40, 0, "END", 1),
        });
        Add(ContentTypes.Combo, "triathlete", new ComboSpec
        {
            Name = T("Üçlü Saldırı", "Triple Strike"), Description = T("Aynı gün üç farklı spor.", "Three different sports on the same day."),
            Icon = "🔱", MinDistinctSports = 3, Reward = R(100, 80, 1, "WIL", 2),
        });

        // ---------------------------------------------------------------- system messages (H4)
        var messages = new (string Tr, string En)[]
        {
            ("[SİSTEM] Bugün de seviye atlamak için bir sebep var, Avcı.", "[SYSTEM] There is a reason to level up today too, Hunter."),
            ("[SİSTEM] Zayıflık bir durumdur, kalıcı değil.", "[SYSTEM] Weakness is a state, not a sentence."),
            ("[SİSTEM] Dünkü sen bugünkü rakibindir.", "[SYSTEM] Yesterday's you is today's opponent."),
            ("[SİSTEM] Görevler seni bekliyor. Kapılar açılmayı bekliyor.", "[SYSTEM] Quests are waiting. Gates are waiting to open."),
            ("[SİSTEM] Bir set daha. Sonra bir set daha.", "[SYSTEM] One more set. Then one more."),
            ("[SİSTEM] Dinlenmek de antrenmanın parçasıdır. Ama bahane değildir.", "[SYSTEM] Rest is part of training. It is not an excuse."),
            ("[SİSTEM] Güç, tekrar edilen küçük adımlardan doğar.", "[SYSTEM] Strength is born from small steps repeated."),
            ("[SİSTEM] En zor tekrar, başlamaktır.", "[SYSTEM] The hardest rep is the first one."),
            ("[SİSTEM] Serin seni izliyor. Kırma onu.", "[SYSTEM] Your streak is watching. Don't break it."),
            ("[SİSTEM] E rütbesi bir başlangıçtır, kader değil.", "[SYSTEM] E-rank is a start, not a fate."),
            ("[SİSTEM] Bugün yaptığın, yarınki statlarındır.", "[SYSTEM] What you do today is tomorrow's stats."),
            ("[SİSTEM] Kimse senin yerine ter dökemez.", "[SYSTEM] No one can sweat for you."),
            ("[SİSTEM] Isınmayı atlayan, sakatlığa davetiye çıkarır.", "[SYSTEM] Skip the warm-up, invite the injury."),
            ("[SİSTEM] Disiplin, motivasyon bittiğinde devreye girer.", "[SYSTEM] Discipline starts where motivation ends."),
            ("[SİSTEM] Her rekor, kırılmak için vardır.", "[SYSTEM] Every record exists to be broken."),
            ("[SİSTEM] Uyandın. Şimdi yüksel.", "[SYSTEM] You have awakened. Now rise."),
        };
        for (var i = 0; i < messages.Length; i++)
            Add(ContentTypes.Message, $"message-{i + 1:00}", new MessageSpec { Text = T(messages[i].Tr, messages[i].En) });

        // ---------------------------------------------------------------- level locks (J8)
        (string Feature, string Tr, string En, int Level)[] locks =
        [
            (LockedFeatures.WeeklyQuests, "Haftalık görevler", "Weekly quests", 2),
            (LockedFeatures.Chains, "Görev zincirleri", "Quest chains", 2),
            (LockedFeatures.HiddenQuests, "Gizli görevler", "Hidden quests", 3),
            ("market", "Market", "Market", 5),
            ("guild", "Lonca", "Guild", 8),
            ("gates", "Kapılar", "Gates", 10),
            ("pvp", "PvP düello", "PvP duels", 15),
            ("awakening", "Uyanış ve sınıflar", "Awakening and classes", 20),
        ];
        foreach (var l in locks)
            Add(ContentTypes.Lock, l.Feature, new LockSpec { Feature = l.Feature, Name = T(l.Tr, l.En), MinLevel = l.Level });

        await db.SaveChangesAsync(ct);
    }
}
