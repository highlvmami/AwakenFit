using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Diagnostics;
using AwakenFit.Domain.FeatureFlags;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Sessions;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Common;

/// <summary>Persistence abstraction used by application services (implemented by Infrastructure's AppDbContext).</summary>
public interface IAppDbContext
{
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<FeatureFlag> FeatureFlags { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<ErrorLog> ErrorLogs { get; }
    DbSet<AppVersionInfo> AppVersionInfos { get; }
    DbSet<MaintenanceState> MaintenanceStates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
