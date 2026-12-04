namespace AwakenFit.Application.Common;

/// <summary>The caller of the current request (resolved from the JWT in the API layer).</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    string? UserName { get; }
    Guid? SessionId { get; }
    IReadOnlyCollection<string> Roles { get; }
    string? IpAddress { get; }
    bool IsInRole(string role);
}
