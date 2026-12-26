using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace AwakenFit.Api.Infrastructure;

/// <summary>Per-IP fixed-window limits. Values come from configuration (RateLimits:*).</summary>
public static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string Refresh = "refresh";
    public const string ClientErrors = "client-errors";
    public const string Uploads = "uploads";

    public static IServiceCollection AddAwakenRateLimits(this IServiceCollection services, IConfiguration config)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (ctx, ct) =>
                await ctx.HttpContext.Response.WriteAsJsonAsync(new ApiError("RATE_LIMITED", "Too many requests, slow down."), ct);

            Add(options, Auth, config.GetValue("RateLimits:AuthPerMinute", 10));
            Add(options, Refresh, config.GetValue("RateLimits:RefreshPerMinute", 30));
            Add(options, ClientErrors, config.GetValue("RateLimits:ClientErrorsPerMinute", 20));
            Add(options, Uploads, config.GetValue("RateLimits:UploadsPerMinute", 10));
        });
        return services;
    }

    private static void Add(RateLimiterOptions options, string name, int permitPerMinute) =>
        options.AddPolicy(name, ctx => RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
}
