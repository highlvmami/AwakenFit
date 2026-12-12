using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Templates;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Persistence.Seed;

/// <summary>
/// Starter catalog: sports, an exercise library with stat weights, and built-in programs. Idempotent by key,
/// so admin edits are never overwritten and new seed entries are added on the next start.
/// </summary>
public static class TrainingSeed
{
    private static LocalizedText T(string tr, string en) => new(tr, en);
    private static Dictionary<string, double> W(params (string Stat, double Weight)[] w) => w.ToDictionary(x => x.Stat, x => x.Weight);

    private sealed record SportSeed(string Key, string Tr, string En, string Icon, SportCategory Category, LoggingMode Mode,
        bool Distance, bool Outdoor, bool Photo, Dictionary<string, double>? Weights);

    /// <summary>Stage 3 body profile per sport: muscles a session loads (B6/I8) and the impossible-speed limit (B7).</summary>
    private static readonly Dictionary<string, (string[] Muscles, double? MaxKmh)> SportBody = new()
    {
        ["running"] = (["quads", "hamstrings", "calves", "glutes"], 25),
        ["walking"] = (["quads", "calves", "glutes"], 10),
        ["cycling"] = (["quads", "glutes", "calves"], 70),
        ["swimming"] = (["lats", "shoulders", "upper-back", "chest"], 8),
        ["yoga"] = (["hamstrings", "lower-back", "shoulders", "abs"], null),
        ["hiit"] = (["quads", "glutes", "abs", "shoulders"], null),
        ["jump-rope"] = (["calves", "quads", "shoulders"], null),
        ["football"] = (["quads", "hamstrings", "calves", "glutes"], 36),
        ["hali-saha"] = (["quads", "hamstrings", "calves", "glutes"], 36),
        ["basketball"] = (["quads", "calves", "shoulders"], null),
        ["volleyball"] = (["shoulders", "quads", "calves"], null),
        ["tennis"] = (["shoulders", "forearms", "quads", "calves"], null),
        ["table-tennis"] = (["forearms", "shoulders"], null),
        ["boxing"] = (["shoulders", "chest", "abs", "calves"], null),
    };

    private static readonly SportSeed[] Sports =
    [
        new("fitness", "Fitness / Ağırlık", "Gym / Weights", "🏋️", SportCategory.Strength, LoggingMode.ExerciseSets, false, false, false, null),
        new("running", "Koşu", "Running", "🏃", SportCategory.Cardio, LoggingMode.Session, true, true, false, W(("END", 0.7), ("AGI", 0.3))),
        new("walking", "Yürüyüş", "Walking", "🚶", SportCategory.Cardio, LoggingMode.Session, true, true, false, W(("END", 0.8), ("WIL", 0.2))),
        new("cycling", "Bisiklet", "Cycling", "🚴", SportCategory.Cardio, LoggingMode.Session, true, true, false, W(("END", 0.7), ("STR", 0.2), ("AGI", 0.1))),
        new("swimming", "Yüzme", "Swimming", "🏊", SportCategory.Cardio, LoggingMode.Session, true, false, false, W(("END", 0.6), ("STR", 0.2), ("FLX", 0.2))),
        new("yoga", "Yoga", "Yoga", "🧘", SportCategory.Mobility, LoggingMode.Session, false, false, false, W(("FLX", 0.8), ("WIL", 0.2))),
        new("hiit", "HIIT", "HIIT", "⚡", SportCategory.Cardio, LoggingMode.Session, false, false, false, W(("END", 0.5), ("AGI", 0.3), ("WIL", 0.2))),
        new("jump-rope", "İp atlama", "Jump rope", "🪢", SportCategory.Cardio, LoggingMode.Session, false, false, false, W(("END", 0.5), ("AGI", 0.4), ("PRE", 0.1))),
        new("football", "Futbol", "Football", "⚽", SportCategory.Team, LoggingMode.Session, true, true, false, W(("END", 0.4), ("AGI", 0.4), ("PRE", 0.1), ("CHA", 0.1))),
        new("hali-saha", "Halı saha", "5-a-side football", "🥅", SportCategory.Team, LoggingMode.Session, false, true, true, W(("END", 0.4), ("AGI", 0.4), ("PRE", 0.1), ("CHA", 0.1))),
        new("basketball", "Basketbol", "Basketball", "🏀", SportCategory.Team, LoggingMode.Session, false, false, false, W(("AGI", 0.4), ("END", 0.3), ("PRE", 0.2), ("CHA", 0.1))),
        new("volleyball", "Voleybol", "Volleyball", "🏐", SportCategory.Team, LoggingMode.Session, false, false, false, W(("AGI", 0.4), ("PRE", 0.3), ("END", 0.2), ("CHA", 0.1))),
        new("tennis", "Tenis", "Tennis", "🎾", SportCategory.Racket, LoggingMode.Session, false, true, false, W(("AGI", 0.4), ("PRE", 0.3), ("END", 0.3))),
        new("table-tennis", "Masa tenisi", "Table tennis", "🏓", SportCategory.Racket, LoggingMode.Session, false, false, false, W(("PRE", 0.5), ("AGI", 0.4), ("INT", 0.1))),
        new("boxing", "Boks", "Boxing", "🥊", SportCategory.Combat, LoggingMode.Session, false, false, false, W(("STR", 0.3), ("AGI", 0.3), ("END", 0.3), ("WIL", 0.1))),
    ];

    private sealed record ExerciseSeed(string Key, string Tr, string En, ExerciseTracking Tracking, string[] Primary, string[] Secondary,
        string? Equipment, int Rest, Dictionary<string, double> Weights, string TipsTr, string TipsEn, string MistakesTr, string MistakesEn);

    private static readonly ExerciseSeed[] Exercises =
    [
        new("bench-press", "Bench press", "Bench press", ExerciseTracking.WeightReps, ["chest"], ["triceps", "shoulders"], "barbell", 150, W(("STR", 0.8), ("END", 0.2)),
            "Kürek kemiklerini geri ve aşağı sabitle.\nBar göğsün alt kısmına insin.\nAyakların yere bassın.", "Pin your shoulder blades back and down.\nLower the bar to the lower chest.\nKeep your feet planted.",
            "Barı göğüste sektirmek.\nKalçayı sehpadan kaldırmak.", "Bouncing the bar off the chest.\nLifting the hips off the bench."),
        new("incline-dumbbell-press", "Eğimli dumbbell press", "Incline dumbbell press", ExerciseTracking.WeightReps, ["chest"], ["shoulders", "triceps"], "dumbbell", 120, W(("STR", 0.8), ("END", 0.2)),
            "Sehpa 30-45 derece olsun.\nDirsekler gövdeye 45 derece açıyla.", "Set the bench to 30-45 degrees.\nKeep elbows about 45 degrees from the torso.",
            "Dumbbell'ları yukarıda çarpıştırmak.", "Clanging the dumbbells together at the top."),
        new("overhead-press", "Omuz press", "Overhead press", ExerciseTracking.WeightReps, ["shoulders"], ["triceps", "abs"], "barbell", 150, W(("STR", 0.8), ("END", 0.1), ("WIL", 0.1)),
            "Karın ve kalçayı sık.\nBar yüzüne yakın, düz bir çizgide kalksın.", "Brace abs and glutes.\nPress in a straight line close to the face.",
            "Belden aşırı geriye eğilmek.", "Leaning back excessively through the lower back."),
        new("lateral-raise", "Yana açış", "Lateral raise", ExerciseTracking.WeightReps, ["shoulders"], [], "dumbbell", 60, W(("STR", 0.6), ("END", 0.4)),
            "Dirsekler hafif bükülü.\nOmuz hizasında dur.", "Keep a slight bend in the elbows.\nStop at shoulder height.",
            "Gövdeyi sallayarak kaldırmak.", "Swinging the torso to lift the weight."),
        new("triceps-pushdown", "Triceps pushdown", "Triceps pushdown", ExerciseTracking.WeightReps, ["triceps"], [], "cable", 60, W(("STR", 0.7), ("END", 0.3)),
            "Dirsekler gövdenin yanında sabit.\nAşağıda kolu tam aç.", "Elbows stay pinned to your sides.\nFully extend at the bottom.",
            "Dirsekleri öne arkaya oynatmak.", "Letting the elbows drift forward and back."),
        new("push-up", "Şınav", "Push-up", ExerciseTracking.BodyweightReps, ["chest"], ["triceps", "shoulders", "abs"], null, 60, W(("STR", 0.7), ("END", 0.3)),
            "Baştan topuğa düz bir çizgi.\nGöğüs yere yakın insin.", "Body in one straight line from head to heels.\nLower the chest close to the floor.",
            "Kalçayı düşürmek veya kaldırmak.\nYarım tekrar.", "Sagging or piking the hips.\nHalf reps."),
        new("dips", "Dips", "Dips", ExerciseTracking.BodyweightReps, ["triceps", "chest"], ["shoulders"], "parallel bars", 90, W(("STR", 0.8), ("END", 0.2)),
            "Omuzlar kulaklardan uzak.\nOmuz dirsek hizasına kadar in.", "Keep shoulders away from the ears.\nDescend until shoulders reach elbow level.",
            "Omzu fazla öne düşürmek.", "Letting the shoulders roll too far forward."),
        new("barbell-row", "Barbell row", "Barbell row", ExerciseTracking.WeightReps, ["upper-back", "lats"], ["biceps", "lower-back"], "barbell", 120, W(("STR", 0.8), ("END", 0.2)),
            "Sırt düz, gövde öne eğik.\nBarı göbeğe doğru çek.", "Flat back, torso hinged forward.\nPull the bar toward the belly button.",
            "Sırtı yuvarlamak.\nGövdeyle sallanarak çekmek.", "Rounding the back.\nUsing body swing to row."),
        new("pull-up", "Barfiks", "Pull-up", ExerciseTracking.BodyweightReps, ["lats"], ["biceps", "upper-back"], "pull-up bar", 120, W(("STR", 0.8), ("END", 0.2)),
            "Tam asılıdan başla.\nÇene barı geçsin.", "Start from a dead hang.\nGet the chin over the bar.",
            "Kipping ile yarım tekrar.", "Half reps with kipping."),
        new("lat-pulldown", "Lat pulldown", "Lat pulldown", ExerciseTracking.WeightReps, ["lats"], ["biceps"], "cable", 90, W(("STR", 0.7), ("END", 0.3)),
            "Barı köprücük kemiğine çek.\nGöğsü yukarıda tut.", "Pull the bar to the collarbone.\nKeep the chest up.",
            "Ense arkasına çekmek.", "Pulling behind the neck."),
        new("dumbbell-curl", "Dumbbell curl", "Dumbbell curl", ExerciseTracking.WeightReps, ["biceps"], ["forearms"], "dumbbell", 60, W(("STR", 0.7), ("END", 0.3)),
            "Dirsekler sabit.\nYavaş indir.", "Keep elbows still.\nLower slowly.",
            "Belden sallanmak.", "Swinging from the lower back."),
        new("face-pull", "Face pull", "Face pull", ExerciseTracking.WeightReps, ["shoulders", "upper-back"], [], "cable", 60, W(("STR", 0.5), ("END", 0.3), ("FLX", 0.2)),
            "İpi yüz hizasına çek, elleri dışa aç.", "Pull the rope to face level and spread the hands apart.",
            "Çok ağır seçip gövdeyle çekmek.", "Going too heavy and leaning back."),
        new("back-squat", "Squat", "Back squat", ExerciseTracking.WeightReps, ["quads", "glutes"], ["hamstrings", "lower-back", "abs"], "barbell", 180, W(("STR", 0.8), ("END", 0.1), ("WIL", 0.1)),
            "Dizler ayak uçları yönünde.\nKalça diz hizasına insin.\nTopuklar yerde.", "Knees track over the toes.\nHips reach knee level.\nHeels stay down.",
            "Dizlerin içe çökmesi.\nTopukların kalkması.", "Knees caving in.\nHeels lifting."),
        new("deadlift", "Deadlift", "Deadlift", ExerciseTracking.WeightReps, ["hamstrings", "glutes", "lower-back"], ["upper-back", "forearms"], "barbell", 180, W(("STR", 0.9), ("WIL", 0.1)),
            "Bar ayak ortasının üstünde.\nSırt nötr, barı bacaklara yakın tut.", "Bar over mid-foot.\nNeutral spine, keep the bar close to the legs.",
            "Sırtı yuvarlamak.\nBarı vücuttan uzaklaştırmak.", "Rounding the back.\nLetting the bar drift away."),
        new("romanian-deadlift", "Romanian deadlift", "Romanian deadlift", ExerciseTracking.WeightReps, ["hamstrings", "glutes"], ["lower-back"], "barbell", 120, W(("STR", 0.7), ("FLX", 0.3)),
            "Kalçayı geriye it.\nDizler hafif bükülü.", "Push the hips back.\nSoft knees.",
            "Squat'a dönüştürmek.", "Turning it into a squat."),
        new("leg-press", "Leg press", "Leg press", ExerciseTracking.WeightReps, ["quads", "glutes"], ["hamstrings"], "machine", 120, W(("STR", 0.8), ("END", 0.2)),
            "Bel sehpaya yapışık.\nDizleri kilitleme.", "Lower back stays on the pad.\nDo not lock the knees.",
            "Kalçanın sehpadan kalkması.", "Hips rolling off the pad."),
        new("lunge", "Lunge", "Lunge", ExerciseTracking.BodyweightReps, ["quads", "glutes"], ["hamstrings", "adductors"], null, 60, W(("STR", 0.5), ("AGI", 0.3), ("END", 0.2)),
            "Gövde dik.\nArka diz yere yaklaşsın.", "Upright torso.\nBack knee comes close to the floor.",
            "Ön dizin içe kaçması.", "Front knee collapsing inward."),
        new("calf-raise", "Baldır kaldırma", "Calf raise", ExerciseTracking.WeightReps, ["calves"], [], "machine", 60, W(("STR", 0.6), ("END", 0.4)),
            "Tam aşağı in, tepede bir saniye dur.", "Full stretch at the bottom, pause at the top.",
            "Zıplar gibi hızlı tekrar.", "Bouncing through fast reps."),
        new("hip-thrust", "Hip thrust", "Hip thrust", ExerciseTracking.WeightReps, ["glutes"], ["hamstrings"], "barbell", 90, W(("STR", 0.8), ("END", 0.2)),
            "Çene göğse yakın.\nTepede kalçayı sık.", "Chin tucked.\nSqueeze the glutes at the top.",
            "Belden aşırı kavis yapmak.", "Overarching the lower back."),
        new("goblet-squat", "Goblet squat", "Goblet squat", ExerciseTracking.WeightReps, ["quads", "glutes"], ["abs"], "dumbbell", 90, W(("STR", 0.6), ("FLX", 0.2), ("END", 0.2)),
            "Ağırlığı göğse yakın tut.\nDirsekler dizlerin içinden geçsin.", "Hold the weight close to the chest.\nElbows track inside the knees.",
            "Gövdeyi öne yığmak.", "Collapsing the torso forward."),
        new("bodyweight-squat", "Vücut ağırlığı squat", "Bodyweight squat", ExerciseTracking.BodyweightReps, ["quads", "glutes"], ["hamstrings"], null, 45, W(("STR", 0.4), ("END", 0.4), ("FLX", 0.2)),
            "Kollar öne uzanabilir.\nTopuklar yerde.", "Arms can reach forward.\nHeels stay down.",
            "Yarım derinlik.", "Shallow depth."),
        new("glute-bridge", "Kalça köprüsü", "Glute bridge", ExerciseTracking.BodyweightReps, ["glutes"], ["hamstrings", "abs"], null, 45, W(("STR", 0.6), ("FLX", 0.2), ("END", 0.2)),
            "Topuklardan it.\nTepede bir saniye bekle.", "Drive through the heels.\nHold one second at the top.",
            "Belden kaldırmak.", "Lifting with the lower back."),
        new("plank", "Plank", "Plank", ExerciseTracking.Duration, ["abs"], ["shoulders", "glutes"], null, 45, W(("END", 0.5), ("STR", 0.3), ("WIL", 0.2)),
            "Karın ve kalçayı sık.\nDüz bir çizgi.", "Brace abs and glutes.\nOne straight line.",
            "Kalçanın düşmesi.", "Hips sagging."),
        new("crunch", "Mekik", "Crunch", ExerciseTracking.BodyweightReps, ["abs"], [], null, 45, W(("STR", 0.5), ("END", 0.5)),
            "Kaburgaları kalçaya yaklaştır.\nBoynu çekme.", "Bring the ribs toward the hips.\nDo not pull on the neck.",
            "Ellerle başı çekmek.", "Yanking the head with the hands."),
        new("hanging-leg-raise", "Asılı bacak kaldırma", "Hanging leg raise", ExerciseTracking.BodyweightReps, ["abs"], ["obliques", "forearms"], "pull-up bar", 60, W(("STR", 0.6), ("END", 0.2), ("WIL", 0.2)),
            "Sallanmadan, kontrollü kaldır.", "Lift with control, no swinging.",
            "Momentum kullanmak.", "Using momentum."),
        new("burpee", "Burpee", "Burpee", ExerciseTracking.BodyweightReps, ["full-body"], ["chest", "quads"], null, 60, W(("END", 0.6), ("AGI", 0.3), ("WIL", 0.1)),
            "Yere in, şınav pozisyonu, zıpla.\nRitmi koru.", "Drop, plank, jump.\nKeep a steady rhythm.",
            "Belin çökmesi.", "Letting the lower back sag."),
        new("mountain-climber", "Mountain climber", "Mountain climber", ExerciseTracking.Duration, ["abs"], ["shoulders", "quads"], null, 45, W(("END", 0.5), ("AGI", 0.5)),
            "Omuzlar bileklerin üstünde.\nDizleri göğse hızlı çek.", "Shoulders over wrists.\nDrive the knees to the chest quickly.",
            "Kalçayı çok yükseltmek.", "Piking the hips too high."),
        new("rowing-machine", "Kürek makinesi", "Rowing machine", ExerciseTracking.DistanceDuration, ["full-body"], ["upper-back", "quads"], "rower", 60, W(("END", 0.8), ("STR", 0.2)),
            "Bacak, gövde, kol sırasıyla çek.", "Drive legs, then body, then arms.",
            "Sadece kollarla çekmek.", "Pulling with the arms only."),
    ];

    private sealed record Item(string Key, int Sets, int? Reps = null, int? Seconds = null, string? Group = null, GroupType Type = GroupType.None, int? Rest = null);

    private sealed record TemplateSeed(string Program, string ProgramTr, string ProgramEn, int Day, string Sport,
        string NameTr, string NameEn, string DescTr, string DescEn, Item[] Items);

    private static readonly TemplateSeed[] Templates =
    [
        new("ppl", "İt-Çek-Bacak (PPL)", "Push Pull Legs", 1, "fitness", "Gün 1: İtiş", "Day 1: Push", "Göğüs, omuz, triceps.", "Chest, shoulders, triceps.",
            [new("bench-press", 4, 8), new("overhead-press", 3, 8), new("incline-dumbbell-press", 3, 10), new("lateral-raise", 3, 15, Group: "a", Type: GroupType.Superset), new("triceps-pushdown", 3, 12, Group: "a", Type: GroupType.Superset)]),
        new("ppl", "İt-Çek-Bacak (PPL)", "Push Pull Legs", 2, "fitness", "Gün 2: Çekiş", "Day 2: Pull", "Sırt ve biceps.", "Back and biceps.",
            [new("barbell-row", 4, 8), new("pull-up", 3, 8), new("lat-pulldown", 3, 10), new("face-pull", 3, 15, Group: "a", Type: GroupType.Superset), new("dumbbell-curl", 3, 12, Group: "a", Type: GroupType.Superset)]),
        new("ppl", "İt-Çek-Bacak (PPL)", "Push Pull Legs", 3, "fitness", "Gün 3: Bacak", "Day 3: Legs", "Bacak ve karın.", "Legs and core.",
            [new("back-squat", 4, 6), new("romanian-deadlift", 3, 10), new("leg-press", 3, 12), new("calf-raise", 4, 15), new("plank", 3, Seconds: 45)]),
        new("fullbody", "Tüm vücut", "Full body", 1, "fitness", "Tüm vücut A", "Full body A", "Haftada 2-3 gün için: her antrenmanda tüm büyük kaslar.", "For 2-3 days a week: every big muscle each session.",
            [new("back-squat", 3, 8), new("bench-press", 3, 8), new("barbell-row", 3, 8), new("overhead-press", 2, 10), new("plank", 3, Seconds: 45)]),
        new("fullbody", "Tüm vücut", "Full body", 2, "fitness", "Tüm vücut B", "Full body B", "Deadlift ağırlıklı ikinci gün.", "Second day built around the deadlift.",
            [new("deadlift", 3, 5), new("incline-dumbbell-press", 3, 10), new("lat-pulldown", 3, 10), new("lunge", 3, 10), new("dumbbell-curl", 2, 12, Group: "a", Type: GroupType.Superset), new("triceps-pushdown", 2, 12, Group: "a", Type: GroupType.Superset)]),
        new("fullbody", "Tüm vücut", "Full body", 3, "fitness", "Tüm vücut C", "Full body C", "Hafif ve hacimli üçüncü gün.", "Lighter, higher-volume third day.",
            [new("leg-press", 3, 12), new("dips", 3, 10), new("pull-up", 3, 8), new("hip-thrust", 3, 10), new("lateral-raise", 3, 15), new("crunch", 3, 20)]),
        new("upper-lower", "Üst-alt gövde", "Upper / lower", 1, "fitness", "Üst gövde A", "Upper A", "Haftada 4 gün: itiş ağırlıklı üst gövde.", "4 days a week: push-focused upper body.",
            [new("bench-press", 4, 6), new("barbell-row", 4, 8), new("overhead-press", 3, 8), new("lat-pulldown", 3, 10), new("triceps-pushdown", 3, 12, Group: "a", Type: GroupType.Superset), new("dumbbell-curl", 3, 12, Group: "a", Type: GroupType.Superset)]),
        new("upper-lower", "Üst-alt gövde", "Upper / lower", 2, "fitness", "Alt gövde A", "Lower A", "Squat ağırlıklı alt gövde.", "Squat-focused lower body.",
            [new("back-squat", 4, 6), new("romanian-deadlift", 3, 8), new("leg-press", 3, 12), new("calf-raise", 4, 15), new("hanging-leg-raise", 3, 12)]),
        new("upper-lower", "Üst-alt gövde", "Upper / lower", 3, "fitness", "Üst gövde B", "Upper B", "Çekiş ağırlıklı üst gövde.", "Pull-focused upper body.",
            [new("pull-up", 4, 8), new("incline-dumbbell-press", 4, 10), new("barbell-row", 3, 10), new("lateral-raise", 3, 15), new("face-pull", 3, 15), new("dips", 3, 10)]),
        new("upper-lower", "Üst-alt gövde", "Upper / lower", 4, "fitness", "Alt gövde B", "Lower B", "Deadlift ağırlıklı alt gövde.", "Deadlift-focused lower body.",
            [new("deadlift", 3, 5), new("goblet-squat", 3, 12), new("hip-thrust", 3, 10), new("lunge", 3, 10), new("calf-raise", 4, 15), new("plank", 3, Seconds: 45)]),
        new("split5", "5 günlük bölgesel", "5-day body-part split", 1, "fitness", "Göğüs", "Chest", "Göğüs ve triceps odaklı gün.", "Chest and triceps day.",
            [new("bench-press", 4, 8), new("incline-dumbbell-press", 4, 10), new("dips", 3, 10), new("push-up", 3, 15), new("triceps-pushdown", 3, 12)]),
        new("split5", "5 günlük bölgesel", "5-day body-part split", 2, "fitness", "Sırt", "Back", "Sırt ve biceps odaklı gün.", "Back and biceps day.",
            [new("deadlift", 3, 5), new("pull-up", 4, 8), new("barbell-row", 4, 8), new("lat-pulldown", 3, 10), new("dumbbell-curl", 3, 12)]),
        new("split5", "5 günlük bölgesel", "5-day body-part split", 3, "fitness", "Omuz", "Shoulders", "Omuz ve karın odaklı gün.", "Shoulders and core day.",
            [new("overhead-press", 4, 8), new("lateral-raise", 4, 15), new("face-pull", 3, 15), new("hanging-leg-raise", 3, 12), new("plank", 3, Seconds: 45)]),
        new("split5", "5 günlük bölgesel", "5-day body-part split", 4, "fitness", "Bacak", "Legs", "Bacak ve kalça odaklı gün.", "Legs and glutes day.",
            [new("back-squat", 4, 6), new("romanian-deadlift", 3, 8), new("leg-press", 3, 12), new("hip-thrust", 3, 10), new("calf-raise", 4, 15)]),
        new("split5", "5 günlük bölgesel", "5-day body-part split", 5, "fitness", "Kollar", "Arms", "Biceps, triceps ve ön kol.", "Biceps, triceps and forearms.",
            [new("dumbbell-curl", 4, 10, Group: "a", Type: GroupType.Superset), new("triceps-pushdown", 4, 12, Group: "a", Type: GroupType.Superset), new("dips", 3, 10), new("push-up", 3, 15), new("crunch", 3, 20)]),
        new("5k-prep", "5K'ya hazırlık", "5K preparation", 1, "running", "Koş-yürü", "Run-walk", "1 dk koş + 2 dk yürü × 8. Konuşabileceğin tempoda.", "1 min run + 2 min walk × 8. Conversational pace.", []),
        new("5k-prep", "5K'ya hazırlık", "5K preparation", 2, "running", "Kolay koşu", "Easy run", "20-25 dk kolay tempo.", "20-25 min at an easy pace.", []),
        new("5k-prep", "5K'ya hazırlık", "5K preparation", 3, "running", "Uzun koşu", "Long run", "Haftanın en uzun koşusu, her hafta +%10.", "Longest run of the week, +10% each week.", []),
        new("home", "Evde ekipmansız", "Home, no equipment", 1, "fitness", "Tüm vücut devre", "Full-body circuit", "Hareketler arası dinlenmeden, tur sonunda 90 sn.", "No rest between moves, 90 s after each round.",
            [new("push-up", 3, 12, Group: "c", Type: GroupType.Circuit, Rest: 90), new("bodyweight-squat", 3, 20, Group: "c", Type: GroupType.Circuit), new("lunge", 3, 12, Group: "c", Type: GroupType.Circuit),
             new("glute-bridge", 3, 15, Group: "c", Type: GroupType.Circuit), new("mountain-climber", 3, Seconds: 30, Group: "c", Type: GroupType.Circuit), new("plank", 3, Seconds: 40, Group: "c", Type: GroupType.Circuit)]),
        new("home", "Evde ekipmansız", "Home, no equipment", 2, "fitness", "Kondisyon", "Conditioning", "Kısa ve yoğun.", "Short and intense.",
            [new("burpee", 4, 10), new("push-up", 3, 15, Group: "a", Type: GroupType.Superset), new("crunch", 3, 20, Group: "a", Type: GroupType.Superset), new("plank", 3, Seconds: 45)]),
        new("dorm", "Yurt odası", "Dorm room", 1, "fitness", "Sessiz tüm vücut", "Quiet full body", "Zıplama yok, komşuları rahatsız etmez.", "No jumping, neighbour friendly.",
            [new("push-up", 3, 12, Group: "a", Type: GroupType.Superset), new("bodyweight-squat", 3, 20, Group: "a", Type: GroupType.Superset),
             new("glute-bridge", 3, 15, Group: "b", Type: GroupType.Superset), new("crunch", 3, 20, Group: "b", Type: GroupType.Superset), new("plank", 3, Seconds: 45)]),
    ];

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var rules = new WorkoutRules();
        var now = DateTimeOffset.UtcNow;

        var sports = await db.Sports.ToDictionaryAsync(s => s.Key, ct);
        for (var i = 0; i < Sports.Length; i++)
        {
            var s = Sports[i];
            if (sports.ContainsKey(s.Key)) continue;
            var sport = Sport.Create(s.Key, T(s.Tr, s.En), s.Icon, s.Category, s.Mode, s.Distance, s.Outdoor, s.Photo, s.Weights, (i + 1) * 10);
            db.Sports.Add(sport);
            sports[s.Key] = sport;
        }
        // Backfill the stage 3 body profile without touching sports an admin already configured.
        foreach (var (key, body) in SportBody)
            if (sports.TryGetValue(key, out var sport) && sport.Muscles.Count == 0 && sport.MaxSpeedKmh is null)
                sport.SetBodyProfile(body.Muscles, body.MaxKmh);

        var exercises = await db.Exercises.ToDictionaryAsync(e => e.Key, ct);
        foreach (var e in Exercises)
        {
            if (exercises.ContainsKey(e.Key)) continue;
            var ex = Exercise.Create(sports["fitness"].Id, e.Key, T(e.Tr, e.En), e.Tracking, e.Primary, e.Secondary, e.Weights, e.Rest,
                e.Equipment, null, T(e.TipsTr, e.TipsEn), T(e.MistakesTr, e.MistakesEn));
            db.Exercises.Add(ex);
            exercises[e.Key] = ex;
        }

        var existing = await db.WorkoutTemplates.Where(t => t.OwnerId == null && t.ProgramKey != null)
            .Select(t => new { t.ProgramKey, t.DayOrder }).ToListAsync(ct);
        var byId = exercises.Values.ToDictionary(e => e.Id);
        foreach (var t in Templates)
        {
            if (existing.Any(x => x.ProgramKey == t.Program && x.DayOrder == t.Day)) continue;
            var items = t.Items.Select(i => new TemplateItemInput(exercises[i.Key].Id, i.Group, i.Type, i.Sets, i.Reps, null, i.Seconds, null,
                i.Rest ?? exercises[i.Key].DefaultRestSeconds)).ToList();
            db.WorkoutTemplates.Add(WorkoutTemplate.Create(null, sports[t.Sport], T(t.NameTr, t.NameEn), T(t.DescTr, t.DescEn), t.Program,
                T(t.ProgramTr, t.ProgramEn), t.Day, items, byId, rules, now));
        }
        await db.SaveChangesAsync(ct);
    }
}
