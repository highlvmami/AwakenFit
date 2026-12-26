namespace AwakenFit.Domain.Profiles;

public enum ProfileVisibility { Public, Friends, Private }

/// <summary>Profile details shown on the profile tab (spec §9).</summary>
public class UserProfile
{
    public const int MaxBioLength = 200;
    public const int MaxFavoriteSports = 5;

    public Guid UserId { get; private set; }
    public string? Bio { get; private set; }
    public List<Guid> FavoriteSportIds { get; private set; } = new();
    /// <summary>Storage path of the processed avatar image.</summary>
    public string? AvatarPath { get; private set; }
    public ProfileVisibility Visibility { get; private set; } = ProfileVisibility.Friends;
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>L7 — this user's invite code (unique), and who invited them.</summary>
    public string? InviteCode { get; private set; }
    public Guid? InvitedById { get; private set; }
    /// <summary>L7 — when the invite reward was paid to both sides.</summary>
    public DateTimeOffset? InviteRewardedAt { get; private set; }
    /// <summary>L8 — others see online / training / last seen only when this is on.</summary>
    public bool ShowOnline { get; private set; } = true;
    public DateTimeOffset? LastSeenAt { get; private set; }
    /// <summary>D6 — what friends see in the activity feed.</summary>
    public Social.FeedSharing Sharing { get; private set; } = new();

    private UserProfile() { }

    public static UserProfile Create(Guid userId, DateTimeOffset now) => new() { UserId = userId, UpdatedAt = now };

    public void Update(string? bio, IEnumerable<Guid>? favoriteSports, ProfileVisibility visibility, DateTimeOffset now)
    {
        var b = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim().ReplaceLineEndings(" ");
        if (b is { Length: > MaxBioLength }) throw new DomainException($"Bio must be at most {MaxBioLength} characters", "BIO_TOO_LONG");
        var favs = (favoriteSports ?? []).Distinct().ToList();
        if (favs.Count > MaxFavoriteSports) throw new DomainException($"At most {MaxFavoriteSports} favorite sports", "TOO_MANY_FAVORITES");
        Bio = b;
        FavoriteSportIds = favs;
        Visibility = visibility;
        UpdatedAt = now;
    }

    public void SetPrivacy(bool showOnline, Social.FeedSharing sharing, DateTimeOffset now)
    {
        ShowOnline = showOnline;
        Sharing = sharing;
        UpdatedAt = now;
    }

    public void EnsureInviteCode(Func<string> generate) => InviteCode ??= generate();

    public void SetInvitedBy(Guid inviter)
    {
        if (inviter == UserId) throw new DomainException("You cannot invite yourself", "INVITE_SELF");
        InvitedById ??= inviter;
    }

    /// <summary>G8 — the inviter deleted their account.</summary>
    public void ForgetInviter() => InvitedById = null;

    public void MarkInviteRewarded(DateTimeOffset now) => InviteRewardedAt ??= now;

    public void Seen(DateTimeOffset now)
    {
        if (LastSeenAt is null || now > LastSeenAt) LastSeenAt = now;
    }

    public void SetBio(string? bio, DateTimeOffset now)
    {
        Bio = string.IsNullOrWhiteSpace(bio) ? null : bio;
        UpdatedAt = now;
    }

    public void SetAvatar(string? path, DateTimeOffset now)
    {
        AvatarPath = path;
        UpdatedAt = now;
    }
}
