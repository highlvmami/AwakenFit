namespace AwakenFit.Domain.Users;

/// <summary>Application roles. Kept as constants so policies and seeding share one source.</summary>
public static class Roles
{
    public const string User = "User";
    public const string Moderator = "Moderator";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = new[] { User, Moderator, Admin };

    /// <summary>Comma separated list usable in [Authorize(Roles = ...)].</summary>
    public const string Staff = Admin + "," + Moderator;
}
