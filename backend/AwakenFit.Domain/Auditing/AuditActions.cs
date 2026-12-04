namespace AwakenFit.Domain.Auditing;

public static class AuditActions
{
    public const string UserRolesChanged = "user.roles.changed";
    public const string FeatureFlagCreated = "feature-flag.created";
    public const string FeatureFlagUpdated = "feature-flag.updated";
    public const string FeatureFlagDeleted = "feature-flag.deleted";
    public const string VersionUpdated = "version.updated";
    public const string MaintenanceChanged = "maintenance.changed";
    public const string SessionRevokedByAdmin = "session.revoked-by-admin";
}
