namespace AwakenFit.Application.Common;

public sealed record UserSummary(Guid Id, string UserName, DateTimeOffset CreatedAt);

/// <summary>Looks up display names for user ids (implemented over Identity in Infrastructure).</summary>
public interface IUserDirectory
{
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
    Task<UserSummary?> GetAsync(Guid id, CancellationToken ct = default);
    Task<UserSummary?> FindByUserNameAsync(string userName, CancellationToken ct = default);
}
