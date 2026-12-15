using System.Text.Json.Nodes;
using System.Text.Json;
using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Persistence.Seed;

/// <summary>
/// Starter Stage 8 content: monsters, gates, weekly bosses, classes, skills, titles and random events. Only missing keys are
/// added, so admin edits survive. Numbers were tuned with the admin balance tester (see GAME_DESIGN §11).
/// </summary>
public static class CombatSeed
{
    private static LocalizedText T(string tr, string en) => new(tr, en);
    private static Dictionary<string, int> S(params (string K, int V)[] v) => v.ToDictionary(x => x.K, x => x.V);
    private static Dictionary<string, double> B(params (string K, double V)[] v) => v.ToDictionary(x => x.K, x => x.V);
    private static Dictionary<string, int> I(params (string K, int V)[] v) => v.ToDictionary(x => x.K, x => x.V);

    private static MonsterSpec M(string tr, string en, string icon, string rank, double hp, double dmg, double def, double hit = 85, double dodge = 5,
        double crit = 5, double speed = 1, double dr = 0, double enrage = 0) => new()
    {
        Name = T(tr, en), Icon = icon, Rank = rank, EnrageBelow = enrage, EnrageMultiplier = 1.3,
        Stats = new MonsterStats { Hp = hp, Damage = dmg, Defense = def, HitRate = hit, DodgeRate = dodge, CritChance = crit, AttackSpeed = speed, DamageReduction = dr },
    };

    public static readonly (string Key, MonsterSpec Spec)[] Monsters =
    [
        ("slime", M("Balçık", "Slime", "🟢", "E", 32, 5, 0, hit: 80, dodge: 0, crit: 3, speed: 0.8)),
        ("goblin", M("Goblin", "Goblin", "👺", "E", 48, 6, 1)),
        ("wolf", M("Gölge kurdu", "Shadow wolf", "🐺", "E", 42, 6, 0, hit: 88, dodge: 10, crit: 8, speed: 1.2)),
        ("skeleton", M("İskelet", "Skeleton", "💀", "E", 62, 8, 2, speed: 0.9)),
        ("orc", M("Ork", "Orc", "👹", "D", 115, 12, 4)),
        ("lizardman", M("Kertenkele adam", "Lizardman", "🦎", "D", 95, 11, 3, dodge: 10, speed: 1.1)),
        ("giant-spider", M("Dev örümcek", "Giant spider", "🕷️", "D", 85, 12, 2, crit: 10, speed: 1.3)),
        ("ice-elf", M("Buz elfi", "Ice elf", "🧝", "C", 240, 24, 6, hit: 90, dodge: 12)),
        ("stone-golem", M("Taş golem", "Stone golem", "🗿", "C", 400, 24, 12, dr: 10, speed: 0.7)),
        ("high-orc", M("Yüce ork", "High orc", "👹", "C", 300, 28, 8, crit: 8)),
        ("naga", M("Naga", "Naga", "🐍", "B", 500, 38, 12, dodge: 12)),
        ("demon-knight", M("İblis şövalye", "Demon knight", "😈", "B", 600, 42, 16, crit: 12, enrage: 0.3)),
        ("ant-soldier", M("Karınca asker", "Ant soldier", "🐜", "A", 640, 48, 20, speed: 1.3)),
        ("dragonkin", M("Ejder soylu", "Dragonkin", "🐲", "A", 880, 56, 25, crit: 10, enrage: 0.3)),
        ("shadow-wraith", M("Gölge hayaleti", "Shadow wraith", "👻", "S", 1250, 85, 28, dodge: 18, speed: 1.2)),
        ("abyss-guard", M("Uçurum muhafızı", "Abyss guard", "🔥", "S", 1600, 95, 35, dr: 10, enrage: 0.3)),
        ("harpy", M("Harpi", "Harpy", "🦅", "D", 120, 13, 3, dodge: 14, speed: 1.3)),
        ("bone-archer", M("Kemik okçu", "Bone archer", "🏹", "C", 260, 26, 6, hit: 92, crit: 12)),
        ("cave-troll", M("Mağara trolü", "Cave troll", "🧌", "C", 520, 30, 10, dr: 8, speed: 0.7)),
        ("fire-imp", M("Ateş cini", "Fire imp", "🔥", "B", 480, 40, 10, crit: 14, speed: 1.3)),
        ("storm-drake", M("Fırtına ejderi", "Storm drake", "⚡", "A", 900, 58, 22, crit: 12, enrage: 0.3)),
        // Dungeon monsters (F-S) and dungeon bosses.
        ("giant-rat", M("Dev fare", "Giant rat", "🐀", "E", 18, 3, 0, hit: 80, dodge: 8, speed: 1.1)),
        ("spore-mushroom", M("Spor mantarı", "Spore mushroom", "🍄", "E", 24, 3, 0, hit: 75, dodge: 0, speed: 0.8)),
        ("cave-bat", M("Mağara yarasası", "Cave bat", "🦇", "E", 16, 3, 0, dodge: 14, speed: 1.4)),
        ("fairy", M("Peri", "Fairy", "🧚", "E", 55, 7, 1, hit: 90, dodge: 18, crit: 10, speed: 1.2)),
        ("dwarf-guard", M("Cüce muhafız", "Dwarf guard", "🪓", "C", 300, 26, 10, dr: 6)),
        ("minotaur", M("Minotor", "Minotaur", "🐂", "B", 620, 44, 14, crit: 10, enrage: 0.3, speed: 0.9)),
        ("dark-giant", M("Kara dev", "Dark giant", "🦍", "A", 1000, 56, 24, dr: 8, speed: 0.8, enrage: 0.3)),
        ("boss-forest-warden", M("Orman bekçisi", "Forest warden", "🌳", "E", 80, 6, 1, enrage: 0.3)),
        ("boss-rat-king", M("Fare kralı", "Rat king", "👑", "E", 90, 6, 1, speed: 1.1, enrage: 0.3)),
        ("boss-mold-mother", M("Küf ana", "Mold mother", "🍄", "E", 85, 5, 2, dr: 5, enrage: 0.3)),
        ("boss-goblin-chief", M("Goblin şefi", "Goblin chief", "👺", "E", 150, 9, 2, enrage: 0.3)),
        ("boss-bone-lord", M("Kemik lordu", "Bone lord", "💀", "E", 165, 10, 3, enrage: 0.3)),
        ("boss-fairy-queen", M("Peri kraliçesi", "Fairy queen", "🧚", "E", 160, 11, 2, dodge: 18, crit: 12, speed: 1.2, enrage: 0.3)),
        ("boss-quarry-brute", M("Ocak canavarı", "Quarry brute", "🪨", "E", 185, 10, 4, dr: 5, enrage: 0.3)),
        ("boss-swamp-serpent", M("Bataklık yılanı", "Swamp serpent", "🐍", "D", 320, 17, 5, crit: 10, enrage: 0.3)),
        ("boss-harpy-matriarch", M("Harpi matriyarkı", "Harpy matriarch", "🦅", "D", 300, 16, 4, dodge: 16, speed: 1.3, enrage: 0.3)),
        ("boss-mine-overseer", M("Maden gözcüsü", "Mine overseer", "⛏️", "D", 340, 18, 6, dr: 6, enrage: 0.3)),
        ("boss-forest-witch", M("Orman cadısı", "Forest witch", "🧙", "D", 310, 18, 4, crit: 14, enrage: 0.3)),
        ("boss-frost-giant", M("Buz devi", "Frost giant", "🧊", "C", 700, 34, 12, dr: 8, speed: 0.8, enrage: 0.3)),
        ("boss-orc-warlord", M("Ork savaş lordu", "Orc warlord", "👹", "C", 740, 36, 12, crit: 10, enrage: 0.3)),
        ("boss-troll-king", M("Troll kralı", "Troll king", "🧌", "C", 780, 35, 12, dr: 10, speed: 0.8, enrage: 0.3)),
        ("boss-dwarf-king", M("Cüce kral", "Dwarf king", "👑", "C", 800, 36, 15, dr: 10, enrage: 0.3)),
        ("boss-leviathan", M("Batık leviathan", "Sunken leviathan", "🐙", "B", 1150, 52, 18, enrage: 0.3)),
        ("boss-forge-titan", M("Demirhane titanı", "Forge titan", "🔥", "B", 1250, 55, 20, crit: 12, enrage: 0.3)),
        ("boss-minotaur-lord", M("Minotor lordu", "Minotaur lord", "🐂", "B", 1300, 56, 20, crit: 12, enrage: 0.3)),
        ("boss-dark-giant", M("Kara dev kral", "Dark giant king", "🦍", "B", 1400, 58, 22, dr: 10, speed: 0.8, enrage: 0.3)),
        ("boss-ant-queen", M("Karınca kraliçesi", "Ant queen", "🐜", "A", 1600, 68, 26, speed: 1.2, enrage: 0.3)),
        ("boss-storm-lord", M("Fırtına lordu", "Storm lord", "⚡", "A", 1650, 72, 26, crit: 14, enrage: 0.3)),
        ("boss-ruin-sovereign", M("Yıkık krallık hükümdarı", "Ruined sovereign", "👑", "A", 1800, 74, 28, dr: 8, enrage: 0.3)),
        ("boss-magma-wyrm", M("Magma ejderi", "Magma wyrm", "🌋", "A", 1900, 76, 28, crit: 14, enrage: 0.3)),
        ("boss-abyss-king", M("Uçurum kralı", "Abyss king", "🔥", "S", 2700, 112, 38, dr: 10, enrage: 0.3)),
        ("boss-void-reaver", M("Boşluk biçici", "Void reaver", "🌑", "S", 2900, 118, 40, dodge: 15, speed: 1.1, enrage: 0.3)),
        ("boss-shadow-monarch", M("Gölge hükümdar", "Shadow monarch", "👑", "S", 3300, 124, 42, dodge: 12, crit: 18, enrage: 0.25)),
        // A5 exam bosses.
        ("exam-d", M("Sınav muhafızı (D)", "Exam warden (D)", "🛡️", "D", 520, 17, 5, enrage: 0.3)),
        ("exam-c", M("Sınav muhafızı (C)", "Exam warden (C)", "🛡️", "C", 1100, 30, 10, enrage: 0.3)),
        ("exam-b", M("Sınav muhafızı (B)", "Exam warden (B)", "🛡️", "B", 2000, 48, 16, crit: 10, enrage: 0.3)),
        ("exam-a", M("Sınav muhafızı (A)", "Exam warden (A)", "🛡️", "A", 3200, 70, 24, crit: 12, enrage: 0.3)),
        ("exam-s", M("Sınav muhafızı (S)", "Exam warden (S)", "👑", "S", 5000, 100, 34, crit: 15, enrage: 0.25)),
    ];

    private static TrainingRequirement Req(QuestMetric metric, double target, int days = 1) => new() { Metric = metric, Target = target, Days = days };

    private static GateSpec G(string tr, string en, string dtr, string den, string icon, string rank, int level, TrainingRequirement req,
        List<List<string>> waves, Reward reward, int clears = 1) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Icon = icon, Rank = rank, MinLevel = level, Requirement = req, Waves = waves, Reward = reward,
        DailyClears = clears,
    };

    public static readonly (string Key, GateSpec Spec)[] Gates =
    [
        ("gate-e-cave", G("Goblin mağarası", "Goblin cave", "Bugün bir antrenman yap, mağara açılsın.", "Train once today and the cave opens.",
            "🕳️", "E", 1, Req(QuestMetric.Workouts, 1), [["slime", "slime"], ["goblin", "goblin"], ["goblin", "wolf"]],
            new Reward { Xp = 40, Gold = 60 }, clears: 2)),
        ("gate-e-crypt", G("Unutulmuş mahzen", "Forgotten crypt", "20 dakika çalış, mahzenin kapısı aralansın.",
            "Train 20 minutes to open the crypt.", "⚰️", "E", 5, Req(QuestMetric.Minutes, 20), [["skeleton", "skeleton"], ["skeleton", "wolf"]],
            new Reward { Xp = 60, Gold = 90, Items = I(("potion-hp", 1)) })),
        ("gate-d-swamp", G("Sisli bataklık", "Misty swamp", "Bugün bir antrenman yeter. Kertenkeleler seni bekliyor.",
            "One workout today is enough. The lizards are waiting.", "🌫️", "D", 10, Req(QuestMetric.Workouts, 1),
            [["lizardman", "lizardman"], ["orc", "giant-spider"]], new Reward { Xp = 100, Gold = 150, Items = I(("chest-wooden", 1)) })),
        ("gate-c-glacier", G("Buzul geçidi", "Glacier pass", "30 dakikalık antrenman kapıyı eritir.", "A 30-minute workout melts the gate.",
            "🧊", "C", 20, Req(QuestMetric.Minutes, 30), [["ice-elf", "ice-elf"], ["stone-golem"]],
            new Reward { Xp = 180, Gold = 260, Items = I(("mat-stone", 2)) })),
        ("gate-c-fortress", G("Ork kalesi", "Orc fortress", "Son 2 günde 2 antrenman yap.", "Train twice in the last 2 days.",
            "🏰", "C", 28, Req(QuestMetric.Workouts, 2, 2), [["high-orc", "high-orc"], ["high-orc", "stone-golem"]],
            new Reward { Xp = 240, Gold = 320, Items = I(("chest-iron", 1)) })),
        ("gate-b-temple", G("Batık tapınak", "Sunken temple", "45 dakika çalış, tapınak yüzeye çıksın.", "Train 45 minutes to raise the temple.",
            "🛕", "B", 35, Req(QuestMetric.Minutes, 45), [["naga", "naga"], ["demon-knight"]],
            new Reward { Xp = 350, Gold = 500, Items = I(("chest-iron", 1)) })),
        ("gate-a-hive", G("Karınca kovanı", "Ant hive", "Bugün 60 dakika antrenman.", "60 minutes of training today.",
            "🐜", "A", 50, Req(QuestMetric.Minutes, 60), [["ant-soldier", "ant-soldier"], ["ant-soldier", "dragonkin"]],
            new Reward { Xp = 600, Gold = 900, Items = I(("chest-golden", 1)) })),
        ("gate-s-abyss", G("Uçurum kapısı", "Abyss gate", "Bugün 75 dakika. Sadece en güçlüler girer.", "75 minutes today. Only the strongest enter.",
            "🌑", "S", 70, Req(QuestMetric.Minutes, 75), [["shadow-wraith", "shadow-wraith"], ["abyss-guard"]],
            new Reward { Xp = 1000, Gold = 1500, Diamonds = 5, Items = I(("chest-golden", 1)) })),
        ("gate-d-aerie", G("Kartal yuvası", "Harpy aerie", "20 dakika çalış, yuvaya tırman.", "Train 20 minutes to climb the aerie.",
            "🪶", "D", 12, Req(QuestMetric.Minutes, 20), [["harpy", "harpy"], ["harpy", "orc"]],
            new Reward { Xp = 120, Gold = 170, Items = I(("potion-hp", 2)) })),
        ("gate-c-troll", G("Troll mağarası", "Troll den", "Son 3 günde 3 antrenman yap.", "Train 3 times in the last 3 days.",
            "🕳️", "C", 24, Req(QuestMetric.Workouts, 3, 3), [["bone-archer", "bone-archer"], ["cave-troll"]],
            new Reward { Xp = 220, Gold = 300, Items = I(("chest-iron", 1)) })),
        ("gate-b-forge", G("Kızıl demirhane", "Crimson forge", "40 dakika çalış, demirhane ısınsın.", "Train 40 minutes to heat the forge.",
            "🌋", "B", 40, Req(QuestMetric.Minutes, 40), [["fire-imp", "fire-imp"], ["demon-knight", "fire-imp"]],
            new Reward { Xp = 420, Gold = 600, Items = I(("chest-golden", 1)) })),
        ("gate-a-storm", G("Fırtına zirvesi", "Storm peak", "Bugün 50 dakika antrenman.", "50 minutes of training today.",
            "⛈️", "A", 55, Req(QuestMetric.Minutes, 50), [["storm-drake", "dragonkin"], ["storm-drake", "storm-drake"]],
            new Reward { Xp = 700, Gold = 1000, Diamonds = 3, Items = I(("chest-golden", 1)) })),
    ];

    /// <summary>Dungeons are fought in three waves: two of monsters, then the boss (see <see cref="GateSpec.Boss"/>).</summary>
    public static readonly (string Key, GateSpec Spec)[] NewGates =
    [
        ("gate-f-silent-forest", D("Sessiz orman", "Silent forest", "Kuşlar susmuş. Bir antrenman yap ve ormana gir.", "The birds went quiet. Train once and enter the forest.",
            "🌲", "F", 1, Req(QuestMetric.Workouts, 1), [["giant-rat", "giant-rat"], ["spore-mushroom", "cave-bat"]], "boss-forest-warden",
            new Reward { Xp = 25, Gold = 40, Items = I(("chest-wooden", 1)) })),
        ("gate-f-sewers", D("Eski kanalizasyon", "Old sewers", "10 dakika hareket et, kapak açılsın.", "Move for 10 minutes and the hatch opens.",
            "🕳️", "F", 1, Req(QuestMetric.Minutes, 10), [["giant-rat", "giant-rat", "giant-rat"], ["cave-bat", "cave-bat"]], "boss-rat-king",
            new Reward { Xp = 30, Gold = 45, Items = I(("chest-wooden", 1)) })),
        ("gate-f-cellar", D("Nemli depo", "Damp cellar", "Bugün bir antrenman yeter.", "One workout today is enough.",
            "🏚️", "F", 2, Req(QuestMetric.Workouts, 1), [["spore-mushroom", "spore-mushroom"], ["giant-rat", "cave-bat"]], "boss-mold-mother",
            new Reward { Xp = 35, Gold = 50, Items = I(("chest-wooden", 1)) })),
        ("gate-e-fairy-glade", D("Peri vadisi", "Fairy glade", "20 dakika çalış, vadinin sisi dağılsın.", "Train 20 minutes to lift the mist.",
            "🧚", "E", 4, Req(QuestMetric.Minutes, 20), [["fairy", "fairy"], ["fairy", "wolf"]], "boss-fairy-queen",
            new Reward { Xp = 70, Gold = 100, Items = I(("chest-wooden", 1), ("potion-hp", 1)) })),
        ("gate-e-quarry", D("Terk edilmiş taş ocağı", "Abandoned quarry", "Son 2 günde 2 antrenman yap.", "Train twice in the last 2 days.",
            "⛏️", "E", 6, Req(QuestMetric.Workouts, 2, 2), [["goblin", "skeleton"], ["skeleton", "skeleton"]], "boss-quarry-brute",
            new Reward { Xp = 80, Gold = 120, Items = I(("chest-wooden", 1), ("mat-stone", 1)) })),
        ("gate-d-mine", D("Karanlık maden", "Dark mine", "25 dakika çalış, fenerini yak.", "Train 25 minutes and light your lantern.",
            "🔦", "D", 11, Req(QuestMetric.Minutes, 25), [["giant-spider", "orc"], ["orc", "lizardman"]], "boss-mine-overseer",
            new Reward { Xp = 130, Gold = 190, Items = I(("chest-iron", 1)) })),
        ("gate-d-witch-wood", D("Cadı ormanı", "Witch wood", "Bugün bir antrenman yap.", "Do one workout today.",
            "🌲", "D", 14, Req(QuestMetric.Workouts, 1), [["fairy", "giant-spider"], ["harpy", "fairy"]], "boss-forest-witch",
            new Reward { Xp = 140, Gold = 200, Items = I(("chest-iron", 1)) })),
        ("gate-c-dwarf-village", D("Cüce köyü", "Dwarf village", "30 dakika çalış, köyün kapıları açılsın.", "Train 30 minutes and the village gates open.",
            "🏘️", "C", 22, Req(QuestMetric.Minutes, 30), [["dwarf-guard", "dwarf-guard"], ["dwarf-guard", "stone-golem"]], "boss-dwarf-king",
            new Reward { Xp = 260, Gold = 360, Items = I(("chest-iron", 1), ("mat-stone", 2)) })),
        ("gate-b-labyrinth", D("Minotor labirenti", "Minotaur labyrinth", "45 dakika çalış, labirentin ağzı açılsın.", "Train 45 minutes to open the labyrinth.",
            "🌀", "B", 38, Req(QuestMetric.Minutes, 45), [["naga", "fire-imp"], ["minotaur", "minotaur"]], "boss-minotaur-lord",
            new Reward { Xp = 450, Gold = 650, Items = I(("chest-golden", 1)) })),
        ("gate-b-dark-keep", D("Kara şato", "Dark keep", "Son 3 günde 3 antrenman yap.", "Train 3 times in the last 3 days.",
            "🏰", "B", 44, Req(QuestMetric.Workouts, 3, 3), [["demon-knight", "minotaur"], ["demon-knight", "fire-imp"]], "boss-dark-giant",
            new Reward { Xp = 500, Gold = 720, Items = I(("chest-golden", 1)) })),
        ("gate-a-ruins", D("Yıkık krallık", "Ruined kingdom", "Bugün 55 dakika antrenman.", "55 minutes of training today.",
            "🏛️", "A", 52, Req(QuestMetric.Minutes, 55), [["dragonkin", "minotaur"], ["dark-giant", "dragonkin"]], "boss-ruin-sovereign",
            new Reward { Xp = 800, Gold = 1200, Diamonds = 2, Items = I(("chest-golden", 1)) })),
        ("gate-a-volcano", D("Volkan çekirdeği", "Volcano core", "Bugün 60 dakika antrenman.", "60 minutes of training today.",
            "🌋", "A", 58, Req(QuestMetric.Minutes, 60), [["fire-imp", "fire-imp", "storm-drake"], ["dark-giant", "dark-giant"]], "boss-magma-wyrm",
            new Reward { Xp = 900, Gold = 1350, Diamonds = 3, Items = I(("chest-golden", 1)) })),
        ("gate-s-void", D("Boşluk kapısı", "Void gate", "Bugün 70 dakika. Geri dönüş yok.", "70 minutes today. There is no way back.",
            "🌑", "S", 72, Req(QuestMetric.Minutes, 70), [["shadow-wraith", "shadow-wraith"], ["abyss-guard", "dark-giant"]], "boss-void-reaver",
            new Reward { Xp = 1300, Gold = 2000, Diamonds = 6, Items = I(("chest-golden", 2)) })),
        ("gate-s-throne", D("Gölge taht", "Shadow throne", "Bugün 80 dakika. Taht seni bekliyor.", "80 minutes today. The throne awaits.",
            "👑", "S", 80, Req(QuestMetric.Minutes, 80), [["abyss-guard", "abyss-guard"], ["shadow-wraith", "dark-giant"]], "boss-shadow-monarch",
            new Reward { Xp = 1600, Gold = 2600, Diamonds = 10, Items = I(("chest-golden", 2)) })),
    ];

    /// <summary>The older gates got a boss wave too, so every dungeon ends the same way.</summary>
    private static readonly Dictionary<string, string> LegacyBosses = new()
    {
        ["gate-e-cave"] = "boss-goblin-chief", ["gate-e-crypt"] = "boss-bone-lord", ["gate-d-swamp"] = "boss-swamp-serpent",
        ["gate-d-aerie"] = "boss-harpy-matriarch", ["gate-c-glacier"] = "boss-frost-giant", ["gate-c-fortress"] = "boss-orc-warlord",
        ["gate-c-troll"] = "boss-troll-king", ["gate-b-temple"] = "boss-leviathan", ["gate-b-forge"] = "boss-forge-titan",
        ["gate-a-hive"] = "boss-ant-queen", ["gate-a-storm"] = "boss-storm-lord", ["gate-s-abyss"] = "boss-abyss-king",
    };

    private static GateSpec D(string tr, string en, string dtr, string den, string icon, string rank, int level, TrainingRequirement req,
        List<List<string>> waves, string boss, Reward reward) => G(tr, en, dtr, den, icon, rank, level, req, waves, reward) with { Boss = boss };

    private static IEnumerable<(string Key, GateSpec Spec)> AllGates() =>
        Gates.Select(g => (g.Key, g.Spec with { Boss = LegacyBosses.GetValueOrDefault(g.Key, "") })).Concat(NewGates);

    private static BossSpec Boss(string tr, string en, string dtr, string den, string icon, string rank, double hp, double dmg, double def,
        List<string> minions, Reward reward, double crit = 8, double speed = 1, int level = 5) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Icon = icon, Rank = rank, MinLevel = level, Minions = minions, Reward = reward,
        Stats = new MonsterStats { Hp = hp, Damage = dmg, Defense = def, HitRate = 88, DodgeRate = 6, CritChance = crit, AttackSpeed = speed },
    };

    public static readonly (string Key, BossSpec Spec)[] Bosses =
    [
        ("boss-orc-warlord", Boss("Ork savaş lordu", "Orc warlord", "İki muhafızıyla gelir. Canı azalınca öfkelenir.",
            "Comes with two guards. Enrages when hurt.", "🪓", "C", 1400, 28, 6, ["orc", "orc"],
            new Reward { Xp = 300, Gold = 500, Diamonds = 5, Items = I(("chest-iron", 1)) })),
        ("boss-frost-giant", Boss("Buz devi", "Frost giant", "Yavaş ama her darbesi ağır.", "Slow, but every blow is heavy.",
            "❄️", "C", 1400, 30, 8, ["ice-elf"], new Reward { Xp = 320, Gold = 520, Diamonds = 5, Items = I(("chest-iron", 1)) }, speed: 0.8)),
        ("boss-swamp-hydra", Boss("Bataklık hidrası", "Swamp hydra", "Hızlı saldırır, yanında kertenkeleler var.",
            "Attacks fast, with lizardmen at its side.", "🐉", "B", 1600, 26, 8, ["lizardman", "lizardman"],
            new Reward { Xp = 360, Gold = 560, Diamonds = 6, Items = I(("chest-iron", 1)) }, speed: 1.2)),
        ("boss-shadow-knight", Boss("Gölge şövalye", "Shadow knight", "Kritik vuruşlarına dikkat.", "Watch out for its critical hits.",
            "🗡️", "B", 1500, 30, 10, ["skeleton", "skeleton"], new Reward { Xp = 360, Gold = 560, Diamonds = 6, Items = I(("chest-golden", 1)) },
            crit: 18)),
        ("boss-cave-troll-king", Boss("Troll kral", "Troll king", "Yavaş ama çok sağlam. Yanında okçular var.", "Slow but tough, with archers at his side.",
            "🧌", "C", 1700, 32, 10, ["cave-troll", "bone-archer"], new Reward { Xp = 340, Gold = 540, Diamonds = 5, Items = I(("chest-iron", 1)) }, speed: 0.8)),
        ("boss-harpy-queen", Boss("Harpi kraliçe", "Harpy queen", "Çok hızlı ve kaçınması zor.", "Very fast and hard to hit.",
            "🦅", "B", 1500, 34, 8, ["harpy", "harpy"], new Reward { Xp = 380, Gold = 580, Diamonds = 6, Items = I(("chest-iron", 1)) }, crit: 14, speed: 1.4)),
        ("boss-inferno-lord", Boss("Cehennem lordu", "Inferno lord", "Ateş cinleriyle gelir, canı azalınca kudurur.", "Comes with fire imps and rages when hurt.",
            "😈", "A", 2600, 52, 18, ["fire-imp", "fire-imp"], new Reward { Xp = 520, Gold = 800, Diamonds = 8, Items = I(("chest-golden", 1)) }, crit: 14, level: 20)),
        ("boss-storm-drake", Boss("Fırtına ejderi", "Storm drake", "Şimşek hızında saldırır.", "Strikes at lightning speed.",
            "⚡", "A", 2800, 56, 22, ["storm-drake"], new Reward { Xp = 560, Gold = 860, Diamonds = 8, Items = I(("chest-golden", 1)) }, crit: 16, speed: 1.2, level: 25)),
    ];

    private static ClassSpec C(string tr, string en, string dtr, string den, string icon, string color, List<string> primary,
        Dictionary<string, int> stats, Dictionary<string, double> bonuses) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Icon = icon, Color = color, Primary = primary, Stats = stats, Bonuses = bonuses,
    };

    public static readonly (string Key, ClassSpec Spec)[] Classes =
    [
        ("warrior", C("Savaşçı", "Warrior", "Ağır ve dengeli. Güç ve dayanıklılıkla öne çıkar.", "Heavy and balanced. Leads with strength and endurance.",
            "⚔️", "#ef4444", ["STR", "END"], S(("STR", 5), ("END", 3)), B(("physicalDamage", 5), ("maxHp", 30)))),
        ("tank", C("Tank", "Tank", "Darbeleri karşılar, ayakta kalır.", "Takes the hits and stays standing.",
            "🛡️", "#64748b", ["END", "FLX"], S(("END", 6), ("STR", 2)), B(("defense", 5), ("damageReduction", 5), ("maxHp", 80)))),
        ("assassin", C("Suikastçı", "Assassin", "Hızlı, kaçamak ve kritik vuruş ustası.", "Fast, evasive and a master of critical hits.",
            "🗡️", "#a855f7", ["AGI", "PRE"], S(("AGI", 5), ("PRE", 3), ("LUK", 2)), B(("critChance", 5), ("dodgeRate", 3), ("attackSpeed", 0.1)))),
        ("mage", C("Büyücü", "Mage", "Yeteneklerle yıkıcı hasar verir.", "Deals devastating damage with skills.",
            "🔮", "#3b82f6", ["INT", "WIL"], S(("INT", 6), ("WIL", 2)), B(("skillDamage", 10), ("maxMp", 40), ("mpRegen", 2)))),
        ("ranger", C("Nişancı", "Ranger", "İsabetli ve ölümcül, uzaktan vurur.", "Precise and deadly from afar.",
            "🏹", "#22c55e", ["PRE", "AGI"], S(("PRE", 5), ("AGI", 3)), B(("hitRate", 5), ("critDamage", 20)))),
        ("healer", C("Şifacı", "Healer", "Kendini iyileştirir, uzun savaşları kazanır.", "Heals itself and wins long fights.",
            "✨", "#facc15", ["WIL", "FLX"], S(("WIL", 4), ("FLX", 4)), B(("hpRegen", 4), ("maxHp", 40), ("mpRegen", 1)))),
    ];

    private static SkillSpec Active(string tr, string en, string dtr, string den, string icon, string? cls, SkillEffect effect, int mp, double power,
        double perLevel, double skillScale, double physScale, int cooldown, int tier = 1, string? requires = null, int level = 1, int max = 5) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Icon = icon, Class = cls, Kind = SkillKind.Active, Effect = effect, MpCost = mp, Power = power,
        PowerPerLevel = perLevel, SkillScale = skillScale, PhysicalScale = physScale, Cooldown = cooldown, Tier = tier, Requires = requires,
        MinLevel = level, MaxLevel = max,
    };

    private static SkillSpec Passive(string tr, string en, string dtr, string den, string icon, string? cls, Dictionary<string, int> stats,
        Dictionary<string, double> bonuses, int tier = 1, string? requires = null, int level = 1, int max = 5) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Icon = icon, Class = cls, Kind = SkillKind.Passive, Stats = stats, Bonuses = bonuses, Tier = tier,
        Requires = requires, MinLevel = level, MaxLevel = max,
    };

    public static readonly (string Key, SkillSpec Spec)[] Skills =
    [
        // Everyone.
        ("power-strike", Active("Güçlü darbe", "Power strike", "Fiziksel hasarın yarısı kadar ek darbe.", "An extra blow worth half your physical damage.",
            "💥", null, SkillEffect.Damage, 8, 12, 5, 0, 0.5, 2)),
        ("second-wind", Active("İkinci nefes", "Second wind", "Canın azaldığında kendini toparlarsın.", "Recover when your HP runs low.",
            "🌬️", null, SkillEffect.Heal, 15, 30, 12, 0.5, 0, 4, level: 5)),
        ("iron-body", Passive("Demir beden", "Iron body", "Her seviye +1 END.", "+1 END per level.", "🧱", null, S(("END", 1)), B())),
        ("keen-eye", Passive("Keskin göz", "Keen eye", "Her seviye +1 % kritik şansı.", "+1 % crit chance per level.", "🎯", null, S(),
            B(("critChance", 1)), tier: 2, requires: "power-strike", level: 10)),
        // Warrior.
        ("warrior-cleave", Active("Yarma", "Cleave", "Güçlü bir savuruş.", "A heavy swing.", "🪓", "warrior", SkillEffect.Damage, 12, 25, 10, 0, 0.8, 2)),
        ("warrior-might", Passive("Savaşçı gücü", "Warrior's might", "Her seviye +2 STR.", "+2 STR per level.", "💪", "warrior", S(("STR", 2)), B())),
        ("warrior-berserk", Active("Çılgınlık", "Berserk", "Vurduğun hasarın yarısı kadar can çalarsın.", "Steal half the damage you deal as HP.",
            "🩸", "warrior", SkillEffect.Drain, 20, 40, 15, 0, 1.0, 3, tier: 2, requires: "warrior-cleave", level: 30)),
        // Tank.
        ("tank-shield-bash", Active("Kalkan darbesi", "Shield bash", "Kalkanla sersemletici vuruş.", "A stunning blow with the shield.",
            "🛡️", "tank", SkillEffect.Damage, 10, 18, 8, 0, 0.5, 2)),
        ("tank-fortress", Passive("Kale", "Fortress", "Her seviye +2 savunma, +20 can.", "+2 defense and +20 HP per level.", "🏯", "tank", S(),
            B(("defense", 2), ("maxHp", 20)))),
        ("tank-endure", Active("Dayan", "Endure", "Büyük bir iyileşme.", "A big heal.", "❤️‍🩹", "tank", SkillEffect.Heal, 18, 60, 20, 0, 0, 4, tier: 2,
            requires: "tank-shield-bash", level: 30)),
        // Assassin.
        ("assassin-backstab", Active("Sırttan bıçak", "Backstab", "Ölümcül bir sürpriz.", "A deadly surprise.", "🔪", "assassin",
            SkillEffect.Damage, 12, 30, 12, 0, 0.7, 3)),
        ("assassin-shadow-step", Passive("Gölge adımı", "Shadow step", "Her seviye +1,5 % kaçınma.", "+1.5 % dodge per level.", "👣", "assassin", S(),
            B(("dodgeRate", 1.5)))),
        ("assassin-venom", Active("Zehir", "Venom", "Hasarın yarısını can olarak alırsın.", "Take half the damage back as HP.", "🧪", "assassin",
            SkillEffect.Drain, 18, 28, 12, 0, 0.6, 2, tier: 2, requires: "assassin-backstab", level: 30)),
        // Mage.
        ("mage-fireball", Active("Ateş topu", "Fireball", "Yetenek hasarıyla büyüyen alev.", "A flame that grows with skill damage.", "🔥", "mage",
            SkillEffect.Damage, 15, 35, 14, 1.2, 0, 1)),
        ("mage-arcane-mind", Passive("Gizemli zihin", "Arcane mind", "Her seviye +25 MP, +3 yetenek hasarı.", "+25 MP and +3 skill damage per level.",
            "🧠", "mage", S(), B(("maxMp", 25), ("skillDamage", 3)))),
        ("mage-meteor", Active("Meteor", "Meteor", "Gökten düşen yıkım.", "Ruin from the sky.", "☄️", "mage", SkillEffect.Damage, 35, 90, 30, 2.0, 0, 4,
            tier: 2, requires: "mage-fireball", level: 30)),
        // Ranger.
        ("ranger-piercing-shot", Active("Delici atış", "Piercing shot", "Zırhı delen ok.", "An arrow that pierces armour.", "🏹", "ranger",
            SkillEffect.Damage, 10, 24, 10, 0, 0.7, 1)),
        ("ranger-eagle-eye", Passive("Kartal gözü", "Eagle eye", "Her seviye +1,5 % isabet, +5 % kritik hasar.", "+1.5 % hit and +5 % crit damage per level.",
            "🦅", "ranger", S(), B(("hitRate", 1.5), ("critDamage", 5)))),
        ("ranger-arrow-rain", Active("Ok yağmuru", "Arrow rain", "Gökyüzünü oklarla doldur.", "Fill the sky with arrows.", "🌧️", "ranger",
            SkillEffect.Damage, 25, 55, 20, 0, 1.0, 3, tier: 2, requires: "ranger-piercing-shot", level: 30)),
        // Healer.
        ("healer-mend", Active("Onarım", "Mend", "Yaralarını kapatır.", "Closes your wounds.", "💚", "healer", SkillEffect.Heal, 12, 45, 18, 0.8, 0, 2)),
        ("healer-light", Active("Kutsal ışık", "Holy light", "Işıkla vurur.", "Strikes with light.", "🌟", "healer", SkillEffect.Damage, 10, 22, 9, 0.8,
            0.3, 1)),
        ("healer-blessing", Passive("Kutsama", "Blessing", "Her seviye +2 can yenilenmesi.", "+2 HP regeneration per level.", "🙏", "healer", S(),
            B(("hpRegen", 2)), tier: 2, requires: "healer-mend", level: 30)),
    ];

    private static TitleSpec Title(string tr, string en, string dtr, string den, string icon, TitleUnlockKind unlock, string value,
        Dictionary<string, int> stats, Dictionary<string, double> bonuses, string? tier = null) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Icon = icon, Unlock = unlock, Value = value, Tier = tier, Stats = stats, Bonuses = bonuses,
    };

    public static readonly (string Key, TitleSpec Spec)[] Titles =
    [
        // Stage 12 — J5 prestige titles
        ("title-prestige", Title("Yeniden Doğan", "Reborn", "İlk kez prestij yap.", "Prestige for the first time.", "🔱", TitleUnlockKind.Prestige, "1",
            S(("WIL", 2)), B())),
        ("title-prestige-5", Title("Sınırsız", "Limitless", "5. prestije ulaş.", "Reach prestige 5.", "♾️", TitleUnlockKind.Prestige, "5",
            S(("WIL", 2), ("STR", 1), ("END", 1)), B())),
        ("title-awakened", Title("Uyanmış", "The Awakened", "20. seviyeye ulaş.", "Reach level 20.", "🌅", TitleUnlockKind.Level, "20",
            S(("WIL", 1)), B(("maxMp", 10)))),
        ("title-d-hunter", Title("D rütbe avcı", "D-rank hunter", "D rütbesine yüksel.", "Rise to D rank.", "🟢", TitleUnlockKind.Rank, "D",
            S(("STR", 1), ("END", 1)), B())),
        ("title-c-hunter", Title("C rütbe avcı", "C-rank hunter", "C rütbesine yüksel.", "Rise to C rank.", "🔵", TitleUnlockKind.Rank, "C",
            S(("STR", 2), ("END", 2), ("AGI", 1)), B())),
        ("title-b-hunter", Title("B rütbe avcı", "B-rank hunter", "B rütbesine yüksel.", "Rise to B rank.", "🟣", TitleUnlockKind.Rank, "B",
            S(("STR", 3), ("END", 3), ("AGI", 2)), B())),
        ("title-a-hunter", Title("A rütbe avcı", "A-rank hunter", "A rütbesine yüksel.", "Rise to A rank.", "🔴", TitleUnlockKind.Rank, "A",
            S(("STR", 4), ("END", 4), ("AGI", 3)), B(("maxHp", 50)))),
        ("title-s-hunter", Title("S rütbe avcı", "S-rank hunter", "S rütbesine yüksel.", "Rise to S rank.", "👑", TitleUnlockKind.Rank, "S",
            S(("STR", 6), ("END", 6), ("AGI", 4)), B(("maxHp", 100), ("critChance", 3)))),
        ("title-champion-d", Title("D rütbe şampiyonu", "Rank D champion", "Sezonu D rütbesinde en çok XP ile bitir.", "Finish a season with the most XP among rank D hunters.", "🟢", TitleUnlockKind.SeasonChampion, "D",
            S(("WIL", 2)), B(("physicalDamage", 4)))),
        ("title-champion-c", Title("C rütbe şampiyonu", "Rank C champion", "Sezonu C rütbesinde en çok XP ile bitir.", "Finish a season with the most XP among rank C hunters.", "🔵", TitleUnlockKind.SeasonChampion, "C",
            S(("WIL", 2)), B(("physicalDamage", 4)))),
        ("title-champion-b", Title("B rütbe şampiyonu", "Rank B champion", "Sezonu B rütbesinde en çok XP ile bitir.", "Finish a season with the most XP among rank B hunters.", "🟣", TitleUnlockKind.SeasonChampion, "B",
            S(("WIL", 2)), B(("physicalDamage", 4)))),
        ("title-champion-a", Title("A rütbe şampiyonu", "Rank A champion", "Sezonu A rütbesinde en çok XP ile bitir.", "Finish a season with the most XP among rank A hunters.", "🔴", TitleUnlockKind.SeasonChampion, "A",
            S(("WIL", 2)), B(("physicalDamage", 4)))),
        ("title-champion-s", Title("S rütbe şampiyonu", "Rank S champion", "Sezonu S rütbesinde en çok XP ile bitir.", "Finish a season with the most XP among rank S hunters.", "👑", TitleUnlockKind.SeasonChampion, "S",
            S(("WIL", 2)), B(("physicalDamage", 4)))),
        ("title-boss-slayer", Title("Boss avcısı", "Boss slayer", "Haftalık bir bossu yen.", "Defeat a weekly boss.", "🐉", TitleUnlockKind.Boss, "1",
            S(), B(("physicalDamage", 3)))),
        ("title-raid-veteran", Title("Baskın gazisi", "Raid veteran", "10 haftalık boss yen.", "Defeat 10 weekly bosses.", "🏆", TitleUnlockKind.Boss, "10",
            S(), B(("physicalDamage", 8), ("critChance", 2)))),
        ("title-collector", Title("Koleksiyoncu", "Collector", "Kodeksin yarısını doldur.", "Fill half of the codex.", "📖", TitleUnlockKind.Codex, "50",
            S(), B(("lootChance", 5)))),
        ("title-push-up-king", Title("Şınav kralı", "Push-up king", "Şınav kralı başarımını kazan.", "Earn the Push-up king achievement.", "💪",
            TitleUnlockKind.Achievement, "push-up-king", S(("STR", 2)), B())),
        ("title-road-runner", Title("Yol koşucusu", "Road runner", "Koşu başarımını kazan.", "Earn the running achievement.", "🏃",
            TitleUnlockKind.Achievement, "road-runner", S(("AGI", 2)), B(("dodgeRate", 1)))),
        ("title-early-bird", Title("Şafak avcısı", "Dawn hunter", "Sabah başarımını kazan.", "Earn the dawn achievement.", "🌄",
            TitleUnlockKind.Achievement, "dawn-hunter", S(("WIL", 2)), B())),
        ("title-night-owl", Title("Gece avcısı", "Night hunter", "Gece başarımını kazan.", "Earn the night achievement.", "🦉",
            TitleUnlockKind.Achievement, "night-hunter", S(("INT", 2)), B())),
        ("title-unbreakable", Title("Kırılmaz", "Unbreakable", "Kırılmaz başarımının altın kademesi.", "Gold tier of the Unbreakable achievement.", "💎",
            TitleUnlockKind.Achievement, "unbreakable", S(("END", 3)), B(("maxHp", 30)), tier: "Gold")),
    ];

    private static EventSpec E(string tr, string en, string dtr, string den, string icon, double hours, TrainingRequirement req, double xp, Reward reward,
        int weight = 10, int level = 1) => new()
    {
        Name = T(tr, en), Description = T(dtr, den), Icon = icon, Hours = hours, Requirement = req, XpMultiplier = xp, Reward = reward, Weight = weight,
        MinLevel = level,
    };

    public static readonly (string Key, EventSpec Spec)[] Events =
    [
        ("event-emergency", E("Acil görev: kaçak kapı", "Emergency quest: runaway gate",
            "Şehirde bir kapı kontrolden çıktı. 3 saat içinde antrenman yap, XP iki katı.",
            "A gate broke loose in the city. Train within 3 hours for double XP.", "🚨", 3, Req(QuestMetric.Workouts, 1), 2,
            new Reward { Xp = 80, Gold = 100 }, weight: 12)),
        ("event-double-xp", E("Çift XP saati", "Double XP hour", "Önümüzdeki 2 saatte 20 dakika çalış.", "Train 20 minutes in the next 2 hours.",
            "⚡", 2, Req(QuestMetric.Minutes, 20), 2, new Reward { Gold = 50 }, weight: 10)),
        ("event-red-gate", E("Kırmızı kapı", "Red gate", "Kırmızı kapı açıldı. 4 saat içinde 45 dakika çalış.",
            "A red gate opened. Train 45 minutes within 4 hours.", "🔴", 4, Req(QuestMetric.Minutes, 45), 1.5,
            new Reward { Xp = 150, Diamonds = 3, Items = I(("chest-iron", 1)) }, weight: 6, level: 10)),
        ("event-merchant", E("Gezgin tüccar", "Wandering merchant", "Tüccar 6 saat şehirde. Bir antrenman yap, iksir bıraksın.",
            "The merchant stays 6 hours. Train once and get potions.", "🧳", 6, Req(QuestMetric.Workouts, 1), 1,
            new Reward { Gold = 80, Items = I(("potion-hp", 2), ("potion-mp", 1)) }, weight: 8)),
    ];

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var existing = (await db.ContentDefinitions.AsNoTracking().Select(c => c.Type + "|" + c.Key).ToListAsync(ct)).ToHashSet();
        var now = DateTimeOffset.UtcNow;
        var order = 0;
        void Add(string type, string key, object spec)
        {
            order += 10;
            if (existing.Contains(type + "|" + key)) return;
            var json = ContentService.Validate(type, JsonSerializer.SerializeToNode(spec, spec.GetType(), ContentService.Json));
            db.ContentDefinitions.Add(ContentDefinition.Create(type, key, json, true, order, now));
        }
        foreach (var (k, s) in Monsters) Add(ContentTypes.Monster, k, s);
        foreach (var (k, s) in AllGates()) Add(ContentTypes.Gate, k, s);
        await db.SaveChangesAsync(ct);
        // Gates seeded before the boss wave existed get their boss once (an admin who already set one is left alone).
        var legacy = await db.ContentDefinitions.Where(c => c.Type == ContentTypes.Gate).ToListAsync(ct);
        foreach (var row in legacy)
        {
            if (!LegacyBosses.TryGetValue(row.Key, out var boss)) continue;
            var node = JsonNode.Parse(row.Json) as JsonObject;
            if (node is null || !string.IsNullOrWhiteSpace(node["boss"]?.GetValue<string>())) continue;
            node["boss"] = boss;
            row.Update(node.ToJsonString(), row.IsActive, row.SortOrder, now);
        }
        foreach (var (k, s) in Bosses) Add(ContentTypes.Boss, k, s);
        foreach (var (k, s) in Classes) Add(ContentTypes.Class, k, s);
        foreach (var (k, s) in Skills) Add(ContentTypes.Skill, k, s);
        foreach (var (k, s) in Titles) Add(ContentTypes.Title, k, s);
        foreach (var (k, s) in Events) Add(ContentTypes.Event, k, s);
        await db.SaveChangesAsync(ct);
    }
}
