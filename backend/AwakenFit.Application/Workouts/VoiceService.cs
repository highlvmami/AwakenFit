using AwakenFit.Application.Common;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Workouts;

public sealed record VoiceParseRequest(string Text, string? Language);

public interface IVoiceService
{
    /// <summary>M8 — understands a spoken command. Never saves: the app asks the user to confirm first.</summary>
    Task<VoiceDraft> ParseAsync(VoiceParseRequest request, CancellationToken ct = default);
}

public sealed class VoiceService(IAppDbContext db, ICurrentUser user) : IVoiceService
{
    public const int MaxLength = 300;

    public async Task<VoiceDraft> ParseAsync(VoiceParseRequest r, CancellationToken ct = default)
    {
        user.RequireUserId();
        var text = (r.Text ?? "").Trim();
        if (text.Length == 0 || text.Length > MaxLength) throw new ValidationAppException("VOICE_INVALID", $"Say 1-{MaxLength} characters");
        var sports = await db.Sports.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);
        var active = sports.Select(s => s.Id).ToList();
        var exercises = await db.Exercises.AsNoTracking().Where(e => active.Contains(e.SportId)).ToListAsync(ct);
        var targets = exercises.Select(e => new VoiceTarget(e.Id, true, e.SportId, Names(e.Name, e.Key)))
            .Concat(sports.Where(s => s.LoggingMode == LoggingMode.Session).Select(s => new VoiceTarget(s.Id, false, s.Id, Names(s.Name, s.Key))))
            .ToList();
        return VoiceCommandParser.Parse(text, r.Language == "en" ? "en" : "tr", targets);
    }

    private static List<string> Names(LocalizedText name, string key)
    {
        var list = new List<string> { name.Tr, key.Replace('-', ' ') };
        if (!string.IsNullOrWhiteSpace(name.En)) list.Add(name.En);
        return list;
    }
}
