using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AwakenFit.Domain.Workouts;

/// <summary>Something a voice command can name: an exercise (with its sport) or a session sport.</summary>
public sealed record VoiceTarget(Guid Id, bool IsExercise, Guid SportId, IReadOnlyList<string> Names);

/// <summary>
/// M8 — what was understood. Nothing is saved from it: the app shows a confirmation with these values and the user saves.
/// </summary>
public sealed record VoiceDraft(
    bool Recognized,
    Guid? ExerciseId,
    Guid? SportId,
    int? Sets,
    int? Reps,
    double? WeightKg,
    int? DurationMinutes,
    double? DistanceKm,
    string Normalized);

/// <summary>
/// M8 — parses commands like "Sistem, şınav kaydet, 20 tekrar", "3 set 12 tekrar bench press 60 kilo",
/// "beş kilometre koşu otuz dakika" or "push-ups twenty reps". Turkish and English number words, "3x12" and "2,5" are
/// understood. Pure, so it is unit-tested; the browser only does speech-to-text.
/// </summary>
public static partial class VoiceCommandParser
{
    private static readonly Dictionary<string, int> TrUnits = new()
    {
        ["sifir"] = 0, ["bir"] = 1, ["iki"] = 2, ["uc"] = 3, ["dort"] = 4, ["bes"] = 5, ["alti"] = 6, ["yedi"] = 7, ["sekiz"] = 8, ["dokuz"] = 9,
    };
    private static readonly Dictionary<string, int> TrTens = new()
    {
        ["on"] = 10, ["yirmi"] = 20, ["otuz"] = 30, ["kirk"] = 40, ["elli"] = 50, ["altmis"] = 60, ["yetmis"] = 70, ["seksen"] = 80, ["doksan"] = 90,
    };
    private static readonly Dictionary<string, int> EnSmall = new()
    {
        ["zero"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9,
        ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16,
        ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19,
    };
    private static readonly Dictionary<string, int> EnTens = new()
    {
        ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50, ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90,
    };

    private static readonly string[] RepUnits = ["tekrar", "kez", "kere", "adet", "tane", "rep", "reps", "repetition", "repetitions", "times"];
    private static readonly string[] SetUnits = ["set", "sets", "seri"];
    private static readonly string[] KgUnits = ["kilo", "kg", "kilogram", "kilograms", "kilos"];
    private static readonly string[] LbUnits = ["lb", "lbs", "pound", "pounds"];
    private static readonly string[] MinuteUnits = ["dakika", "dk", "minute", "minutes", "min", "mins"];
    private static readonly string[] HourUnits = ["saat", "hour", "hours"];
    private static readonly string[] KmUnits = ["kilometre", "km", "kilometer", "kilometers", "kilometres"];
    private static readonly string[] MeterUnits = ["metre", "meter", "meters", "metres", "m"];
    private static readonly string[] MileUnits = ["mil", "mile", "miles"];

    public static VoiceDraft Parse(string? text, string language, IReadOnlyList<VoiceTarget> targets)
    {
        var tokens = Tokenize(text ?? "", language == "en");
        var normalized = string.Join(' ', tokens);

        // The longest name that matches whole words (Turkish suffixes allowed: "şınavı", "koşusu").
        VoiceTarget? target = null;
        var bestLength = 0;
        var used = new HashSet<int>();
        foreach (var t in targets)
        foreach (var name in t.Names)
        {
            var nameTokens = Tokenize(name, language == "en").Where(x => !double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _)).ToList();
            if (nameTokens.Count == 0) continue;
            var at = Find(tokens, nameTokens);
            var length = nameTokens.Sum(x => x.Length);
            if (at >= 0 && (length > bestLength || (length == bestLength && t.IsExercise && target is { IsExercise: false })))
            {
                target = t;
                bestLength = length;
                used = Enumerable.Range(at, nameTokens.Count).ToHashSet();
            }
        }

        int? sets = null, reps = null, minutes = null;
        double? kg = null, km = null;
        double? bare = null;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (used.Contains(i)) continue;
            var tok = tokens[i];
            var sx = SetsByReps().Match(tok);
            if (sx.Success)
            {
                sets ??= int.Parse(sx.Groups[1].Value, CultureInfo.InvariantCulture);
                reps ??= int.Parse(sx.Groups[2].Value, CultureInfo.InvariantCulture);
                continue;
            }
            if (!double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) continue;
            var unit = i + 1 < tokens.Count ? tokens[i + 1] : "";
            // "3 x 12" (spoken "üçe on iki" arrives as digits from most engines).
            if (unit == "x" && i + 2 < tokens.Count && int.TryParse(tokens[i + 2], NumberStyles.None, CultureInfo.InvariantCulture, out var r2))
            {
                sets ??= (int)n;
                reps ??= r2;
                i += 2;
                continue;
            }
            if (Is(unit, RepUnits)) reps ??= (int)n;
            else if (Is(unit, SetUnits)) sets ??= (int)n;
            else if (Is(unit, KgUnits)) kg ??= n;
            else if (Is(unit, LbUnits)) kg ??= Math.Round(n * 0.45359237, 1);
            else if (Is(unit, MinuteUnits)) minutes ??= (int)Math.Round(n);
            else if (Is(unit, HourUnits)) minutes ??= (int)Math.Round(n * 60);
            else if (Is(unit, KmUnits)) km ??= n;
            else if (Is(unit, MeterUnits)) km ??= Math.Round(n / 1000, 3);
            else if (Is(unit, MileUnits)) km ??= Math.Round(n * 1.609344, 2);
            else
            {
                bare ??= n;
                continue;
            }
            i++; // the unit word is consumed
        }
        // "20 şınav": a number without a unit is the reps of an exercise.
        if (reps is null && bare is { } b && target is { IsExercise: true }) reps = (int)b;

        return new VoiceDraft(target is not null, target is { IsExercise: true } ? target.Id : null, target?.SportId,
            Positive(sets), Positive(reps), kg is > 0 ? kg : null, Positive(minutes), km is > 0 ? km : null, normalized);
    }

    private static int? Positive(int? v) => v is > 0 ? v : null;

    /// <summary>Lower-cases with Turkish rules, folds diacritics, turns number words into digits and splits into words.</summary>
    public static List<string> Tokenize(string text, bool english)
    {
        var lower = text.ToLower(english ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("tr-TR"));
        lower = DecimalComma().Replace(lower, "$1.$2");
        var sb = new StringBuilder(lower.Length);
        foreach (var c in lower)
        {
            sb.Append(c switch
            {
                'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', 'â' => 'a', 'î' => 'i', 'û' => 'u', '×' => 'x',
                _ when char.IsLetterOrDigit(c) || c == '.' => c,
                _ => ' ',
            });
        }
        var words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim('.')).Where(w => w.Length > 0).ToList();
        return Numbers(words, english);
    }

    /// <summary>Joins number words ("yirmi beş" → 25, "iki buçuk" → 2.5, "one hundred twenty" → 120).</summary>
    private static List<string> Numbers(List<string> words, bool english)
    {
        var result = new List<string>();
        var i = 0;
        while (i < words.Count)
        {
            var (value, used) = english ? ReadEnglish(words, i) : ReadTurkish(words, i);
            if (used == 0)
            {
                result.Add(words[i]);
                i++;
                continue;
            }
            result.Add(value.ToString(CultureInfo.InvariantCulture));
            i += used;
        }
        return result;
    }

    private static (double Value, int Used) ReadTurkish(List<string> w, int start)
    {
        double total = 0, chunk = 0;
        var i = start;
        var any = false;
        while (i < w.Count)
        {
            var x = w[i];
            if (TrUnits.TryGetValue(x, out var u)) chunk += u;
            else if (TrTens.TryGetValue(x, out var t)) chunk += t;
            else if (x == "yuz") chunk = (chunk == 0 ? 1 : chunk) * 100;
            else if (x == "bin") { total += (chunk == 0 ? 1 : chunk) * 1000; chunk = 0; }
            else if (x is "bucuk" && any) { chunk += 0.5; i++; break; }
            else break;
            any = true;
            i++;
        }
        return any ? (total + chunk, i - start) : (0, 0);
    }

    private static (double Value, int Used) ReadEnglish(List<string> w, int start)
    {
        double total = 0, chunk = 0;
        var i = start;
        var any = false;
        while (i < w.Count)
        {
            var x = w[i];
            if (EnSmall.TryGetValue(x, out var s)) chunk += s;
            else if (EnTens.TryGetValue(x, out var t)) chunk += t;
            else if (x == "hundred" && any) chunk *= 100;
            else if (x == "thousand" && any) { total += chunk * 1000; chunk = 0; }
            else if (x == "and" && any && i + 1 < w.Count && (EnSmall.ContainsKey(w[i + 1]) || EnTens.ContainsKey(w[i + 1]))) { i++; continue; }
            else if (x == "half" && any) { chunk += 0.5; i++; break; }
            else break;
            any = true;
            i++;
        }
        return any ? (total + chunk, i - start) : (0, 0);
    }

    /// <summary>A unit word, also with a short Turkish suffix ("kiloyla", "dakikalık", "tekrarlık").</summary>
    private static bool Is(string word, string[] units) =>
        units.Any(u => word == u || (u.Length >= 3 && word.StartsWith(u, StringComparison.Ordinal) && word.Length - u.Length <= 4));

    /// <summary>Index where every name word starts a following text word (suffixes allowed), or -1.</summary>
    private static int Find(List<string> text, List<string> name)
    {
        for (var i = 0; i + name.Count <= text.Count; i++)
        {
            var ok = true;
            for (var j = 0; j < name.Count && ok; j++)
                ok = text[i + j].StartsWith(name[j], StringComparison.Ordinal) && text[i + j].Length - name[j].Length <= 4;
            if (ok) return i;
        }
        return -1;
    }

    [GeneratedRegex(@"(\d)[,](\d)")]
    private static partial Regex DecimalComma();

    [GeneratedRegex(@"^(\d{1,3})x(\d{1,4})$")]
    private static partial Regex SetsByReps();
}
