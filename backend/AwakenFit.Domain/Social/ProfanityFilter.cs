using System.Globalization;
using System.Text;

namespace AwakenFit.Domain.Social;

/// <summary>O7 — the word list, edited from the admin panel.</summary>
public sealed class ProfanitySettings
{
    public const string SettingKey = "profanity";

    public bool Enabled { get; init; } = true;

    /// <summary>
    /// One entry per word. A trailing <c>*</c> also matches every word that starts with it (Turkish suffixes: "salak*" catches
    /// "salaksın"). Entries are compared after <see cref="ProfanityFilter.Normalize"/>, so "s4l4k" and "SALAK" are the same.
    /// </summary>
    public List<string> Words { get; init; } = DefaultWords();

    public static List<string> DefaultWords() =>
    [
        // Turkish
        "amk", "aq", "amq", "amına", "aminak*", "amcık*", "orospu*", "orosbu*", "piç", "piçler", "piçin", "yarrak*", "yarak*",
        "sik", "sikik*", "sikiş*", "sikis*", "siktir*", "sikerim*", "sikeyim*", "sokarım*", "göt", "götveren*", "gotveren*", "ibne*",
        "kahpe*", "pezevenk*", "puşt*", "pust*", "gavat*", "yavşak*", "yavsak*", "şerefsiz*", "serefsiz*", "haysiyetsiz*",
        "aptal*", "salak*", "gerizekalı*", "mal", "dangalak*",
        // English
        "fuck*", "fck*", "shit*", "bitch*", "bastard*", "asshole*", "dick", "dickhead*", "cunt*", "whore*", "slut*", "motherfucker*",
        "retard*", "fag*", "faggot*", "nigger*", "nigga*", "wanker*", "twat*",
    ];

    public void Validate()
    {
        if (Words.Count > 2000) throw new DomainException("At most 2000 words", "PROFANITY_INVALID");
        if (Words.Any(w => string.IsNullOrWhiteSpace(w) || w.Length > 40)) throw new DomainException("Words must be 1-40 characters", "PROFANITY_INVALID");
    }
}

/// <summary>
/// O7 — Turkish and English profanity filter. Text is lower-cased with Turkish rules, Turkish letters are folded to ASCII,
/// look-alike digits and symbols are mapped to letters and repeated letters are collapsed, so "S1kkkk" and "şik" compare equal.
/// User names and guild names are blocked; chat and bios are masked with stars.
/// </summary>
public sealed class ProfanityFilter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private readonly HashSet<string> _exact = new(StringComparer.Ordinal);
    private readonly List<string> _prefixes = [];

    public bool Enabled { get; }

    public ProfanityFilter(ProfanitySettings settings)
    {
        Enabled = settings.Enabled;
        foreach (var raw in settings.Words)
        {
            var w = raw.Trim();
            var prefix = w.EndsWith('*');
            var n = Normalize(prefix ? w[..^1] : w);
            if (n.Length == 0) continue;
            if (prefix) _prefixes.Add(n);
            else _exact.Add(n);
        }
    }

    /// <summary>Lower-case (Turkish), fold diacritics, map look-alikes, keep letters only and collapse repeats.</summary>
    public static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        char prev = '\0';
        foreach (var raw in text.ToLower(Turkish))
        {
            var c = raw switch
            {
                'ı' or 'i' or '1' or '!' or '|' or 'í' or 'ì' or 'î' => 'i',
                'ş' or '5' or '$' => 's',
                'ğ' or '9' => 'g',
                'ü' or 'û' or 'ú' => 'u',
                'ö' or '0' or 'ô' or 'ó' => 'o',
                'ç' => 'c',
                '3' or 'é' or 'è' or 'ê' => 'e',
                '4' or '@' or 'â' or 'á' or 'à' => 'a',
                '7' => 't',
                '8' => 'b',
                _ => raw,
            };
            if (c is < 'a' or > 'z') continue;
            if (c == prev) continue;
            sb.Append(c);
            prev = c;
        }
        return sb.ToString();
    }

    private bool Matches(string normalizedToken) =>
        normalizedToken.Length > 0 && (_exact.Contains(normalizedToken) || _prefixes.Any(p => normalizedToken.StartsWith(p, StringComparison.Ordinal)));

    private static IEnumerable<(int Start, int Length)> Tokens(string text)
    {
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var part = i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '@' or '$' or '!' or '|');
            if (part && start < 0) start = i;
            else if (!part && start >= 0)
            {
                yield return (start, i - start);
                start = -1;
            }
        }
    }

    /// <summary>True when any word of the text is on the list.</summary>
    public bool ContainsProfanity(string? text) =>
        Enabled && !string.IsNullOrEmpty(text) && Tokens(text).Any(t => Matches(Normalize(text.Substring(t.Start, t.Length))));

    /// <summary>
    /// Names have no spaces ("xXsalakXx", "big_fuck_99"), so besides whole parts every prefix entry (<c>word*</c>) of four or
    /// more letters is also looked for inside the name. Exact entries only match whole parts, which keeps names like "Aminah" safe.
    /// </summary>
    public bool IsOffensiveName(string? name)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(name)) return false;
        if (ContainsProfanity(name.Replace('_', ' ').Replace('.', ' ').Replace('-', ' '))) return true;
        var n = Normalize(name);
        return _prefixes.Where(w => w.Length >= 4).Any(w => n.Contains(w, StringComparison.Ordinal));
    }

    /// <summary>Replaces every listed word with stars of the same length.</summary>
    public string Mask(string text)
    {
        if (!Enabled || string.IsNullOrEmpty(text)) return text;
        var chars = text.ToCharArray();
        var changed = false;
        foreach (var (start, length) in Tokens(text))
        {
            if (!Matches(Normalize(text.Substring(start, length)))) continue;
            for (var i = start; i < start + length; i++) chars[i] = '*';
            changed = true;
        }
        return changed ? new string(chars) : text;
    }
}
