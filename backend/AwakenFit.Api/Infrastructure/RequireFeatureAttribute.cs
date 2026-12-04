using AwakenFit.Application.Common;
using AwakenFit.Application.FeatureFlags;
using AwakenFit.Domain.FeatureFlags;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AwakenFit.Api.Infrastructure;

/// <summary>O6 — returns 404 FEATURE_DISABLED when the flag is off for the caller.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequireFeatureAttribute(string key) : Attribute, IAsyncActionFilter
{
    public string Key { get; } = key;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        var user = services.GetRequiredService<ICurrentUser>();
        var flags = services.GetRequiredService<IFeatureFlagService>();
        if (!await flags.IsEnabledAsync(Key, new FeatureContext(user.UserId, user.Roles), context.HttpContext.RequestAborted))
        {
            context.Result = new NotFoundObjectResult(new ApiError("FEATURE_DISABLED", $"Feature '{Key}' is disabled"));
            return;
        }
        await next();
    }
}
