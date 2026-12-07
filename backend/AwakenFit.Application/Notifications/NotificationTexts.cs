using System.Text.Json;
using AwakenFit.Domain.Notifications;

namespace AwakenFit.Application.Notifications;

/// <summary>
/// N3 — "System" style notification texts in Turkish and English (texts.tr.json, texts.en.json). Admins can override any text
/// (<see cref="NotificationSettings.Texts"/>). Placeholders look like {user}.
/// </summary>
public static class NotificationTexts
{
    private static readonly Dictionary<string, Dictionary<string, (string Title, string Body)>> Texts = new();
    /// <summary>Label groups ("_reactions", "_ticketStatus", …) per language.</summary>
    private static readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> Labels = new();

    public static readonly IReadOnlyList<string> Languages = ["tr", "en"];

    static NotificationTexts()
    {
        foreach (var lang in Languages)
        {
            using var stream = typeof(NotificationTexts).Assembly.GetManifestResourceStream($"AwakenFit.Notifications.texts.{lang}.json")
                ?? throw new InvalidOperationException($"Missing notification texts for {lang}");
            using var doc = JsonDocument.Parse(stream);
            var map = new Dictionary<string, (string, string)>();
            var labels = Labels[lang] = new Dictionary<string, Dictionary<string, string>>();
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Name.StartsWith('_'))
                {
                    labels[p.Name] = p.Value.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString() ?? x.Name);
                    continue;
                }
                map[p.Name] = (p.Value.GetProperty("title").GetString() ?? "", p.Value.GetProperty("body").GetString() ?? "");
            }
            Texts[lang] = map;
        }
    }

    public static string Lang(string? language) => language is not null && Texts.ContainsKey(language) ? language : "tr";

    /// <summary>The built-in text, before overrides (the admin screen shows these as defaults).</summary>
    public static (string Title, string Body) Default(string lang, string type) =>
        Texts[Lang(lang)].TryGetValue(type, out var t) ? t : ("[SİSTEM]", "");

    public static string Reaction(string lang, string key) => Label(lang, "_reactions", key);

    public static string Label(string? lang, string group, string key) =>
        Labels.TryGetValue(Lang(lang), out var g) && g.TryGetValue(group, out var r) && r.TryGetValue(key, out var v) ? v : key;

    public static (string Title, string Body) Render(string? language, string type, IReadOnlyDictionary<string, string> args,
        IReadOnlyDictionary<string, string>? overrides = null)
    {
        var lang = Lang(language);
        var (title, body) = Default(lang, type);
        if (overrides is not null)
        {
            if (overrides.TryGetValue($"{lang}.{type}.title", out var t) && !string.IsNullOrWhiteSpace(t)) title = t;
            if (overrides.TryGetValue($"{lang}.{type}.body", out var b) && !string.IsNullOrWhiteSpace(b)) body = b;
        }
        return (Fill(title, args), Fill(body, args));
    }

    public static string Fill(string template, IReadOnlyDictionary<string, string> args)
    {
        var s = template;
        foreach (var (k, v) in args) s = s.Replace("{" + k + "}", v);
        return s;
    }

    public static IReadOnlyList<string> Types => NotificationTypes.All;

    /// <summary>
    /// Every text key: the types plus their variants (e.g. "raid-won" is sent with the type "raid", so muting "raid" mutes it too).
    /// Admins can override each of them.
    /// </summary>
    public static IReadOnlyList<string> Keys => Texts["tr"].Keys.OrderBy(k => NotificationTypes.All.Contains(k) ? 0 : 1).ToList();
}
