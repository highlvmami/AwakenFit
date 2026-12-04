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

    public void SetAvatar(string? path, DateTimeOffset now)
    {
        AvatarPath = path;
        UpdatedAt = now;
    }
}
