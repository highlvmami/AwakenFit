namespace AwakenFit.Application.Common;

public sealed record UserSummary(Guid Id, string UserName, DateTimeOffset CreatedAt, string Language = "tr");

/// <summary>Looks up display names for user ids (implemented over Identity in Infrastructure).</summary>
public interface IUserDirectory
{
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
    Task<UserSummary?> GetAsync(Guid id, CancellationToken ct = default);
    Task<UserSummary?> FindByUserNameAsync(string userName, CancellationToken ct = default);

    /// <summary>D1 — users whose name starts with <paramref name="prefix"/> (case-insensitive), locked accounts left out.</summary>
    Task<IReadOnlyList<UserSummary>> SearchAsync(string prefix, int take, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, UserSummary>> GetManyAsync(IEnumerable<Guid> ids, CancellationToken ct = default);

    /// <summary>Every account that can sign in (scheduled notifications walk this list).</summary>
    Task<IReadOnlyList<UserSummary>> ListActiveAsync(CancellationToken ct = default);
}
