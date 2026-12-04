namespace AwakenFit.Application.Common;

/// <summary>Looks up display names for user ids (implemented over Identity in Infrastructure).</summary>
public interface IUserDirectory
{
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
}
