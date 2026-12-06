using AwakenFit.Application.Settings;
using AwakenFit.Domain.Social;

namespace AwakenFit.Application.Social;

/// <summary>O7 — the filter built from the admin word list (the settings service caches the list).</summary>
public interface IProfanityService
{
    Task<ProfanityFilter> GetAsync(CancellationToken ct = default);
}

public sealed class ProfanityService(ISystemSettingsService settings) : IProfanityService
{
    private static readonly object Gate = new();
    private static ProfanitySettings? _source;
    private static ProfanityFilter? _filter;

    public async Task<ProfanityFilter> GetAsync(CancellationToken ct = default)
    {
        var s = await settings.GetProfanityAsync(ct);
        lock (Gate)
        {
            if (!ReferenceEquals(s, _source) || _filter is null)
            {
                _filter = new ProfanityFilter(s);
                _source = s;
            }
            return _filter;
        }
    }
}
