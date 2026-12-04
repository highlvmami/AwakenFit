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

public static class CurrentUserExtensions
{
    /// <summary>The signed-in user's id; endpoints using this are always [Authorize].</summary>
    public static Guid RequireUserId(this ICurrentUser user) =>
        user.UserId ?? throw new UnauthorizedAppException("UNAUTHORIZED", "Sign in required");
}
