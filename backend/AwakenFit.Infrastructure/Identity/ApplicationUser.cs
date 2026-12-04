using Microsoft.AspNetCore.Identity;

namespace AwakenFit.Infrastructure.Identity;

/// <summary>
/// Account record managed by ASP.NET Core Identity (password hashing, lockout, roles).
/// <c>EmailConfirmed</c> is inherited; confirmation is not enforced yet (spec §2) but the flag is ready.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Set when an admin issues a temporary password; the client forces a password change.</summary>
    public bool MustChangePassword { get; set; }

    public string PreferredLanguage { get; set; } = "tr";

    /// <summary>Stable Google account id ("sub") for G7.</summary>
    public string? GoogleSubject { get; set; }

    /// <summary>When the user accepted the privacy notice (KVKK aydınlatma metni).</summary>
    public DateTimeOffset? PrivacyAcceptedAt { get; set; }
}
