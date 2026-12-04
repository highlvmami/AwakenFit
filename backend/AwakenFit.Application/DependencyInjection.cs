using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Diagnostics;
using AwakenFit.Application.FeatureFlags;
using AwakenFit.Application.Operations;
using AwakenFit.Application.Sessions;
using AwakenFit.Application.Versioning;
using Microsoft.Extensions.DependencyInjection;

namespace AwakenFit.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();
        services.AddScoped<IVersionService, VersionService>();
        services.AddScoped<IMaintenanceService, MaintenanceService>();
        services.AddScoped<IErrorLogService, ErrorLogService>();
        services.AddScoped<ISessionService, SessionService>();
        return services;
    }
}
