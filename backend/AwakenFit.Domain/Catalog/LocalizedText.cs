namespace AwakenFit.Domain.Catalog;

/// <summary>
/// Admin-managed content in both app languages (G4). Turkish is required; English falls back to Turkish.
/// UI strings stay in i18n files; this is only for data that admins create.
/// </summary>
public sealed record LocalizedText(string Tr, string? En = null)
{
    public static LocalizedText Required(string? tr, string? en, string field, int max)
    {
        if (string.IsNullOrWhiteSpace(tr)) throw new DomainException($"{field} (tr) is required");
        if (tr.Length > max || (en?.Length ?? 0) > max) throw new DomainException($"{field} must be at most {max} characters");
        return new LocalizedText(tr.Trim(), string.IsNullOrWhiteSpace(en) ? null : en.Trim());
    }

    public static LocalizedText Optional(string? tr, string? en, string field, int max)
    {
        if ((tr?.Length ?? 0) > max || (en?.Length ?? 0) > max) throw new DomainException($"{field} must be at most {max} characters");
        return new LocalizedText(tr?.Trim() ?? string.Empty, string.IsNullOrWhiteSpace(en) ? null : en.Trim());
    }
}
