using System.Text.RegularExpressions;

namespace AwakenFit.Domain.Character;

/// <summary>Slots a character part can fill. Body proportions and colours are not parts, they are sliders and pickers.</summary>
public static class PartSlots
{
    public const string Hair = "hair";
    public const string Beard = "beard";
    public const string Eyes = "eyes";
    public const string Brows = "brows";
    public const string Nose = "nose";
    public const string Mouth = "mouth";
    public const string Mark = "mark";
    public const string Head = "head";
    public const string Torso = "torso";
    public const string Hands = "hands";
    public const string Legs = "legs";
    public const string Feet = "feet";
    public const string Accessory = "accessory";
    public const string Pose = "pose";
    public const string Expression = "expression";
    /// <summary>K7 — profile background (also the 3D scene backdrop).</summary>
    public const string Background = "background";
    /// <summary>K7 — profile frame.</summary>
    public const string Frame = "frame";
    /// <summary>A ready-made costume (a full outfit model); overrides the clothing slots when set.</summary>
    public const string Costume = "costume";
    /// <summary>Stage 7 — only items show here (C1 weapon, necklace).</summary>
    public const string Weapon = "weapon";
    public const string Necklace = "necklace";

    /// <summary>Slots that hold exactly one part (or none where <see cref="Optional"/>).</summary>
    public static readonly IReadOnlyList<string> Single =
        [Hair, Beard, Eyes, Brows, Nose, Mouth, Head, Torso, Hands, Legs, Feet, Pose, Expression, Background, Frame, Costume];

    /// <summary>Slots that hold a short list of parts.</summary>
    public static readonly IReadOnlyList<string> Multi = [Mark, Accessory];

    /// <summary>Single slots that may be left empty (bald, clean-shaven, bare-headed...).</summary>
    public static readonly IReadOnlySet<string> Optional = new HashSet<string> { Hair, Beard, Head, Hands, Frame, Costume };

    /// <summary>Clothing slots get their own colour.</summary>
    public static readonly IReadOnlyList<string> Clothing = [Head, Torso, Hands, Legs, Feet];

    /// <summary>Slots that only equipment and cosmetics fill; the appearance never holds them.</summary>
    public static readonly IReadOnlyList<string> GearOnly = [Weapon, Necklace];

    public static IEnumerable<string> All => Single.Concat(Multi);

    public static bool IsKnown(string slot) => All.Contains(slot) || GearOnly.Contains(slot);
}

public static class Genders
{
    public static readonly string[] All = ["male", "female"];
}

public static class BodyTypes
{
    public static readonly string[] All = ["slim", "athletic", "heavy"];
}

/// <summary>Proportions as multipliers around 1.0.</summary>
public sealed record BodyShape
{
    public const double Min = 0.85, Max = 1.15;

    public string Type { get; init; } = "athletic";
    public double Height { get; init; } = 1;
    public double Width { get; init; } = 1;
    public double Shoulders { get; init; } = 1;
    public double Head { get; init; } = 1;
    public double Legs { get; init; } = 1;

    public void Validate()
    {
        if (!BodyTypes.All.Contains(Type)) throw new DomainException("Unknown body type", "CHARACTER_INVALID");
        foreach (var v in new[] { Height, Width, Shoulders, Head, Legs })
        {
            if (double.IsNaN(v) || v < Min || v > Max)
                throw new DomainException($"Body proportions must be between {Min} and {Max}", "CHARACTER_INVALID");
        }
    }
}

/// <summary>
/// Everything the user chose for their 3D character (spec §8). Part keys point at "part" content, so new hair styles,
/// clothes or backgrounds are added as data. Keys are checked against the catalogue and unlock rules in the application layer.
/// </summary>
public sealed partial record CharacterAppearance
{
    public const int MaxMarks = 3;
    public const int MaxAccessories = 3;

    public BodyShape Body { get; init; } = new();
    /// <summary>"male" or "female": which base body the 3D character uses. Older saves have none and stay male.</summary>
    public string Gender { get; init; } = "male";
    public string SkinColor { get; init; } = "#c68e6a";
    public string EyeColor { get; init; } = "#3b2a1a";
    public string HairColor { get; init; } = "#1f1b24";
    public string BeardColor { get; init; } = "#1f1b24";
    /// <summary>Single slot → part key. A missing optional slot means "none".</summary>
    public Dictionary<string, string> Parts { get; init; } = new();
    /// <summary>Clothing slot → colour.</summary>
    public Dictionary<string, string> Colors { get; init; } = new();
    /// <summary>Tattoos and scars.</summary>
    public List<string> Marks { get; init; } = new();
    public List<string> Accessories { get; init; } = new();

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    public static bool IsColor(string? value) => value is not null && HexColor().IsMatch(value);

    public void Validate()
    {
        Body.Validate();
        if (!Genders.All.Contains(Gender)) throw new DomainException("Unknown gender", "CHARACTER_INVALID");
        foreach (var c in new[] { SkinColor, EyeColor, HairColor, BeardColor }.Concat(Colors.Values))
        {
            if (!IsColor(c)) throw new DomainException("Colours must look like #a1b2c3", "CHARACTER_INVALID");
        }
        foreach (var slot in Parts.Keys)
        {
            if (!PartSlots.Single.Contains(slot)) throw new DomainException($"Unknown slot '{slot}'", "CHARACTER_INVALID");
        }
        foreach (var slot in Colors.Keys)
        {
            if (!PartSlots.Clothing.Contains(slot)) throw new DomainException($"Slot '{slot}' has no colour", "CHARACTER_INVALID");
        }
        if (Marks.Count > MaxMarks || Accessories.Count > MaxAccessories)
            throw new DomainException($"At most {MaxMarks} marks and {MaxAccessories} accessories", "CHARACTER_INVALID");
        if (Marks.Distinct().Count() != Marks.Count || Accessories.Distinct().Count() != Accessories.Count)
            throw new DomainException("Duplicate marks or accessories", "CHARACTER_INVALID");
    }

    /// <summary>All part keys this appearance uses, with their slot.</summary>
    public IEnumerable<(string Slot, string Key)> UsedParts() =>
        Parts.Select(p => (p.Key, p.Value))
            .Concat(Marks.Select(k => (PartSlots.Mark, k)))
            .Concat(Accessories.Select(k => (PartSlots.Accessory, k)));
}

/// <summary>K5 — a named outfit the user can switch to with one tap.</summary>
public sealed record SavedLook
{
    public const int MaxNameLength = 30;

    public int Slot { get; init; }
    public string Name { get; init; } = string.Empty;
    public CharacterAppearance Appearance { get; init; } = new();
    public DateTimeOffset SavedAt { get; init; }
}

/// <summary>The user's character: current appearance and saved looks.</summary>
public class UserCharacter
{
    public Guid UserId { get; private set; }
    public CharacterAppearance Appearance { get; private set; } = new();
    public List<SavedLook> Looks { get; private set; } = new();
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserCharacter() { }

    public static UserCharacter Create(Guid userId, CharacterAppearance appearance, DateTimeOffset now) => new()
    {
        UserId = userId, Appearance = appearance, CreatedAt = now, UpdatedAt = now,
    };

    public void SetAppearance(CharacterAppearance appearance, DateTimeOffset now)
    {
        appearance.Validate();
        Appearance = appearance;
        UpdatedAt = now;
    }

    public SavedLook SaveLook(int slot, string name, int slots, DateTimeOffset now)
    {
        if (slot < 1 || slot > slots) throw new DomainException($"Look slot must be 1-{slots}", "LOOK_SLOT");
        name = (name ?? string.Empty).Trim();
        if (name.Length is 0 or > SavedLook.MaxNameLength)
            throw new DomainException($"Look name must be 1-{SavedLook.MaxNameLength} characters", "CHARACTER_INVALID");
        var look = new SavedLook { Slot = slot, Name = name, Appearance = Appearance, SavedAt = now };
        Looks = Looks.Where(l => l.Slot != slot).Append(look).OrderBy(l => l.Slot).ToList();
        UpdatedAt = now;
        return look;
    }

    public void ApplyLook(int slot, DateTimeOffset now)
    {
        var look = Looks.FirstOrDefault(l => l.Slot == slot) ?? throw new DomainException("This look slot is empty", "LOOK_SLOT");
        Appearance = look.Appearance;
        UpdatedAt = now;
    }

    public void DeleteLook(int slot, DateTimeOffset now)
    {
        Looks = Looks.Where(l => l.Slot != slot).ToList();
        UpdatedAt = now;
    }
}
