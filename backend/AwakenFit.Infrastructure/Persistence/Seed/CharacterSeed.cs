using System.Text.Json;
using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Character;
using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Persistence.Seed;

/// <summary>
/// Starter Stage 6 parts (spec §8, K7). Only missing keys are added, so admin edits survive. Each part names a client
/// renderer (<c>shape</c>); new variants of a shape (colours, params) can be added in Admin → Content without code.
/// </summary>
public static class CharacterSeed
{
    private static UnlockRule Level(int level) => new() { Kind = UnlockKind.Level, Level = level };
    private static UnlockRule Rank(string rank) => new() { Kind = UnlockKind.Rank, Rank = rank };
    private static UnlockRule Achievement(string key) => new() { Kind = UnlockKind.Achievement, Achievement = key };
    private static UnlockRule Prestige(int level) => new() { Kind = UnlockKind.Prestige, Prestige = level };
    private static UnlockRule Event(string key) => new() { Kind = UnlockKind.Event, Event = key };

    private sealed record P(string Key, string Slot, string Tr, string En, string Shape, string? Color = null, string? Color2 = null,
        UnlockRule? Unlock = null, bool Default = false, Dictionary<string, double>? Params = null);

    private static readonly P[] Parts =
    [
        // hair
        new("hair-short", PartSlots.Hair, "Kısa", "Short", "short", Default: true),
        new("hair-buzz", PartSlots.Hair, "Asker tıraşı", "Buzz cut", "buzz"),
        new("hair-spiky", PartSlots.Hair, "Diken", "Spiky", "spiky"),
        new("hair-slick", PartSlots.Hair, "Geriye taralı", "Slicked back", "slick"),
        new("hair-long", PartSlots.Hair, "Uzun", "Long", "long"),
        new("hair-ponytail", PartSlots.Hair, "At kuyruğu", "Ponytail", "ponytail"),
        new("hair-bun", PartSlots.Hair, "Topuz", "Bun", "bun"),
        new("hair-mohawk", PartSlots.Hair, "Mohikan", "Mohawk", "mohawk", Unlock: Level(5)),
        // beard
        new("beard-stubble", PartSlots.Beard, "Kirli sakal", "Stubble", "stubble"),
        new("beard-goatee", PartSlots.Beard, "Keçi sakalı", "Goatee", "goatee"),
        new("beard-full", PartSlots.Beard, "Gür sakal", "Full beard", "full"),
        // face
        new("eyes-round", PartSlots.Eyes, "Yuvarlak", "Round", "round", Default: true),
        new("eyes-narrow", PartSlots.Eyes, "Çekik", "Narrow", "narrow"),
        new("eyes-sharp", PartSlots.Eyes, "Keskin", "Sharp", "sharp"),
        new("brows-straight", PartSlots.Brows, "Düz", "Straight", "straight", Default: true),
        new("brows-arched", PartSlots.Brows, "Kavisli", "Arched", "arched"),
        new("brows-thick", PartSlots.Brows, "Kalın", "Thick", "thick"),
        new("nose-small", PartSlots.Nose, "Küçük", "Small", "small", Default: true),
        new("nose-wide", PartSlots.Nose, "Geniş", "Wide", "wide"),
        new("nose-pointed", PartSlots.Nose, "Sivri", "Pointed", "pointed"),
        new("mouth-thin", PartSlots.Mouth, "İnce", "Thin", "thin", Default: true),
        new("mouth-full", PartSlots.Mouth, "Dolgun", "Full", "full"),
        new("mouth-wide", PartSlots.Mouth, "Geniş", "Wide", "wide"),
        // costumes: ready-made outfit models (the client loads /models/costumes/<shape>.glb)
        new("costume-adventurer", PartSlots.Costume, "Maceracı", "Adventurer", "adventurer", Unlock: Level(10)),
        new("costume-casual-hoodie", PartSlots.Costume, "Kapüşonlu günlük", "Casual hoodie", "casual-hoodie"),
        new("costume-worker", PartSlots.Costume, "İşçi", "Worker", "worker"),
        new("costume-farmer", PartSlots.Costume, "Çiftçi", "Farmer", "farmer", Unlock: Level(5)),
        new("costume-beach", PartSlots.Costume, "Plaj", "Beach", "beach", Unlock: Level(5)),
        new("costume-casual-2", PartSlots.Costume, "Günlük", "Casual", "casual-2", Unlock: Level(8)),
        new("costume-suit", PartSlots.Costume, "Takım elbise", "Suit", "suit", Unlock: Level(12)),
        new("costume-punk", PartSlots.Costume, "Punk", "Punk", "punk", Unlock: Level(15)),
        new("costume-swat", PartSlots.Costume, "Özel tim", "Special forces", "swat", Unlock: Level(20)),
        new("costume-spacesuit", PartSlots.Costume, "Uzay giysisi", "Spacesuit", "spacesuit", Unlock: Rank("B")),
        new("costume-king", PartSlots.Costume, "Kral", "King", "king", Unlock: Rank("A")),
        // marks
        new("scar-eye", PartSlots.Mark, "Göz yarası", "Eye scar", "scar-eye"),
        new("scar-cheek", PartSlots.Mark, "Yanak yarası", "Cheek scar", "scar-cheek"),
        new("tattoo-arm", PartSlots.Mark, "Kol dövmesi", "Arm tattoo", "tattoo-arm", "#1e293b"),
        new("tattoo-rune", PartSlots.Mark, "Rün dövmesi", "Rune tattoo", "tattoo-rune", "#38bdf8", Unlock: Level(10)),
        // clothing
        new("head-headband", PartSlots.Head, "Bandana", "Headband", "headband", "#dc2626"),
        new("head-cap", PartSlots.Head, "Şapka", "Cap", "cap", "#1e293b"),
        new("head-hood", PartSlots.Head, "Kapüşon", "Hood", "hood", "#111827"),
        new("head-helmet", PartSlots.Head, "Avcı miğferi", "Hunter helmet", "helmet", "#64748b", Unlock: Rank("C")),
        new("torso-tshirt", PartSlots.Torso, "Tişört", "T-shirt", "tshirt", "#1e3a8a", Default: true),
        new("torso-tank", PartSlots.Torso, "Atlet", "Tank top", "tank", "#e5e7eb"),
        new("torso-bare", PartSlots.Torso, "Çıplak gövde", "Bare torso", "bare", "#c68e6a"),
        new("torso-hoodie", PartSlots.Torso, "Kapüşonlu", "Hoodie", "hoodie", "#374151"),
        new("torso-jacket", PartSlots.Torso, "Avcı ceketi", "Hunter jacket", "jacket", "#0f172a", "#38bdf8", Unlock: Level(3)),
        new("torso-armor", PartSlots.Torso, "Zırh", "Armor", "armor", "#475569", "#94a3b8", Unlock: Level(15)),
        new("torso-cloak", PartSlots.Torso, "Gölge pelerini", "Shadow cloak", "cloak", "#0b0b14", "#7c3aed", Unlock: Rank("A")),
        new("hands-wraps", PartSlots.Hands, "Bandaj", "Hand wraps", "wraps", "#f1f5f9"),
        new("hands-gloves", PartSlots.Hands, "Eldiven", "Gloves", "gloves", "#111827"),
        new("hands-gauntlets", PartSlots.Hands, "Demir eldiven", "Gauntlets", "gauntlets", "#64748b", Unlock: Achievement("iron-eater")),
        new("legs-joggers", PartSlots.Legs, "Eşofman", "Joggers", "joggers", "#111827", Default: true),
        new("legs-shorts", PartSlots.Legs, "Şort", "Shorts", "shorts", "#1f2937"),
        new("legs-cargo", PartSlots.Legs, "Kargo", "Cargo pants", "cargo", "#3f3f46"),
        new("legs-greaves", PartSlots.Legs, "Zırhlı pantolon", "Greaves", "greaves", "#475569", Unlock: Level(15)),
        new("feet-sneakers", PartSlots.Feet, "Spor ayakkabı", "Sneakers", "sneakers", "#f8fafc", Default: true),
        new("feet-boots", PartSlots.Feet, "Bot", "Boots", "boots", "#292524"),
        new("feet-runners", PartSlots.Feet, "Koşu ayakkabısı", "Running shoes", "sneakers", "#f97316", Unlock: Achievement("road-runner")),
        // accessories
        new("acc-necklace", PartSlots.Accessory, "Kolye", "Necklace", "necklace", "#e5e7eb"),
        new("acc-earring", PartSlots.Accessory, "Küpe", "Earring", "earring", "#facc15"),
        new("acc-watch", PartSlots.Accessory, "Akıllı saat", "Smart watch", "watch", "#0f172a"),
        new("acc-glasses", PartSlots.Accessory, "Gözlük", "Glasses", "glasses", "#111827"),
        new("acc-scarf", PartSlots.Accessory, "Atkı", "Scarf", "scarf", "#b91c1c", Unlock: Level(8)),
        // poses and expressions (also used by photo mode)
        new("pose-stand", PartSlots.Pose, "Dik duruş", "Stand", "stand", Default: true),
        new("pose-hero", PartSlots.Pose, "Kahraman", "Hero", "hero"),
        new("pose-fight", PartSlots.Pose, "Dövüş", "Fighting stance", "fight"),
        new("pose-flex", PartSlots.Pose, "Kas gösterisi", "Flex", "flex", Unlock: Level(3)),
        new("pose-meditate", PartSlots.Pose, "Meditasyon", "Meditate", "meditate", Unlock: Achievement("dawn-hunter")),
        new("pose-victory", PartSlots.Pose, "Zafer", "Victory", "victory", Unlock: Achievement("record-breaker")),
        new("expr-neutral", PartSlots.Expression, "Sakin", "Calm", "neutral", Default: true),
        new("expr-smile", PartSlots.Expression, "Gülümseme", "Smile", "smile"),
        new("expr-focused", PartSlots.Expression, "Odaklı", "Focused", "focused"),
        new("expr-angry", PartSlots.Expression, "Öfkeli", "Angry", "angry"),
        new("expr-smirk", PartSlots.Expression, "Kendinden emin", "Smirk", "smirk"),
        // K7 profile backgrounds and frames
        new("bg-system", PartSlots.Background, "Sistem", "System", "gradient", "#0b1a33", "#38bdf8", Default: true),
        new("bg-stars", PartSlots.Background, "Gece göğü", "Night sky", "stars", "#030712", "#94a3b8"),
        new("bg-gate", PartSlots.Background, "Mavi kapı", "Blue gate", "gate", "#020617", "#38bdf8", Unlock: Level(5)),
        new("bg-city", PartSlots.Background, "Gece şehri", "Night city", "city", "#0f172a", "#f59e0b", Unlock: Achievement("night-hunter")),
        new("bg-red-gate", PartSlots.Background, "Kızıl kapı", "Red gate", "gate", "#1a0505", "#ef4444", Unlock: Achievement("dungeon-escape")),
        new("bg-dawn", PartSlots.Background, "Şafak", "Dawn", "gradient", "#1e1b4b", "#fb923c", Unlock: Achievement("dawn-hunter")),
        new("bg-throne", PartSlots.Background, "Hükümdar salonu", "Monarch hall", "pillars", "#09090b", "#7c3aed", Unlock: Rank("S")),
        new("frame-simple", PartSlots.Frame, "Sade", "Simple", "simple", "#334155"),
        new("frame-neon", PartSlots.Frame, "Neon", "Neon", "neon", "#38bdf8", Unlock: Level(2)),
        new("frame-double", PartSlots.Frame, "Çift çizgi", "Double", "double", "#94a3b8", Unlock: Level(10)),
        new("frame-rank", PartSlots.Frame, "Rütbe", "Rank", "rank", Unlock: Rank("D")),
        new("frame-flame", PartSlots.Frame, "Alev", "Flame", "flame", "#f97316", "#facc15", Unlock: Achievement("unbreakable")),
        new("frame-gold", PartSlots.Frame, "Altın", "Gold", "gold", "#facc15", "#a16207", Unlock: Achievement("all-rounder")),
        // Stage 12 — prestige (J5) and event (F1) cosmetics
        new("frame-prestige", PartSlots.Frame, "Prestij", "Prestige", "gold", "#c084fc", "#581c87", Unlock: Prestige(1)),
        new("frame-prestige-3", PartSlots.Frame, "Yükselmiş", "Ascended", "flame", "#e879f9", "#7c3aed", Unlock: Prestige(3)),
        new("bg-prestige", PartSlots.Background, "Prestij salonu", "Prestige hall", "pillars", "#0b0716", "#c084fc", Unlock: Prestige(1)),
        new("frame-first-gate", PartSlots.Frame, "İlk Kapı", "First Gate", "neon", "#22d3ee", "#a855f7", Unlock: Event("first-gate")),
        new("bg-first-gate", PartSlots.Background, "Açılış kapısı", "Opening gate", "gate", "#020617", "#a855f7", Unlock: Event("first-gate")),
    ];

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var existing = (await db.ContentDefinitions.AsNoTracking().Where(c => c.Type == ContentTypes.Part).Select(c => c.Key).ToListAsync(ct)).ToHashSet();
        var order = 0;
        foreach (var p in Parts)
        {
            order += 10;
            if (existing.Contains(p.Key)) continue;
            var spec = new PartSpec
            {
                Name = new LocalizedText(p.Tr, p.En), Slot = p.Slot, Shape = p.Shape, Color = p.Color, Color2 = p.Color2, Unlock = p.Unlock,
                IsDefault = p.Default, Params = p.Params ?? new(),
            };
            var json = ContentService.Validate(ContentTypes.Part, JsonSerializer.SerializeToNode(spec, ContentService.Json));
            db.ContentDefinitions.Add(ContentDefinition.Create(ContentTypes.Part, p.Key, json, true, order, DateTimeOffset.UtcNow));
        }
        await db.SaveChangesAsync(ct);
    }
}
