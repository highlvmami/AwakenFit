using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace AwakenFit.Api.Infrastructure;

/// <summary>Marks endpoints that need a token with the lock icon (R2) and lists required roles in the description.</summary>
public sealed class AuthorizeOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var method = context.MethodInfo;
        var attributes = method.GetCustomAttributes(true)
            .Concat(method.DeclaringType?.GetCustomAttributes(true) ?? Array.Empty<object>())
            .ToList();
        if (attributes.OfType<IAllowAnonymous>().Any() || !attributes.OfType<IAuthorizeData>().Any()) return;

        var roles = attributes.OfType<IAuthorizeData>().Where(a => !string.IsNullOrEmpty(a.Roles)).Select(a => a.Roles!).ToList();
        if (roles.Count > 0)
            operation.Description = $"{operation.Description}\n\n**Requires role:** {string.Join(" AND ", roles.Select(r => $"({r})"))}".Trim();

        operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Missing or invalid access token" });
        operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Insufficient role" });
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = Array.Empty<string>(),
        });
    }
}
