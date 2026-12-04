using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AwakenFit.Application.Common;
using AwakenFit.Infrastructure.Auth;

namespace AwakenFit.Api.Infrastructure;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                                         ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? UserName => Principal?.FindFirstValue(JwtRegisteredClaimNames.UniqueName)
                               ?? Principal?.FindFirstValue(ClaimTypes.Name);

    public Guid? SessionId => Guid.TryParse(Principal?.FindFirstValue(AwakenClaims.SessionId), out var id) ? id : null;

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList() ?? (IReadOnlyCollection<string>)Array.Empty<string>();

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
