using AwakenFit.Application.Profiles;
using AwakenFit.Application.Progression;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Social;

namespace AwakenFit.Application.Social;

/// <summary>How the viewer relates to a user: none, friend, outgoing (I asked), incoming (they asked), blocked (I blocked them), self.</summary>
public static class Relations
{
    public const string Self = "self";
    public const string None = "none";
    public const string Friend = "friend";
    public const string Outgoing = "outgoing";
    public const string Incoming = "incoming";
    public const string Blocked = "blocked";
}

public sealed record PresenceDto(PresenceStatus Status, DateTimeOffset? LastSeen);

public sealed record UserCardDto(Guid Id, string UserName, int Level, string Rank, string? ClassKey, string? TitleKey, LocalizedText? Title,
    bool HasAvatar, string Relation, PresenceDto? Presence);

public sealed record FriendRequestDto(Guid Id, UserCardDto User, DateTimeOffset CreatedAt);

public sealed record FriendDto(UserCardDto User, DateTimeOffset Since);

public sealed record FriendsDto(IReadOnlyList<FriendDto> Friends, IReadOnlyList<FriendRequestDto> Incoming, IReadOnlyList<FriendRequestDto> Outgoing,
    IReadOnlyList<UserCardDto> Blocked, int MaxFriends);

public sealed record FriendRequestBody(string? UserName, Guid? UserId);

/// <summary>Another user's profile as the viewer may see it. With <see cref="Visible"/> false only the card is filled.</summary>
public sealed record PublicProfileDto(UserCardDto User, bool Visible, ProfileVisibility Visibility, string? Bio, IReadOnlyList<Guid> FavoriteSportIds,
    DateTimeOffset JoinedAt, ProfileHighlightsDto? Highlights, IReadOnlyList<StatDto>? Stats, int Records, bool CanMessage, Guid? FriendRequestId);

public sealed record CompareSideDto(UserCardDto User, IReadOnlyList<StatDto> Stats, IReadOnlyList<DerivedValueDto> Derived,
    ProfileHighlightsDto Highlights);

public sealed record CompareRecordDto(string Kind, Guid SourceId, string Type, double? Mine, double? Theirs);

/// <summary>L1 — two profiles side by side.</summary>
public sealed record CompareDto(CompareSideDto Me, CompareSideDto Them, IReadOnlyList<CompareRecordDto> Records);

public sealed record InvitedUserDto(string UserName, int Level, bool Rewarded, DateTimeOffset JoinedAt);

public sealed record InviteDto(string Code, IReadOnlyList<InvitedUserDto> Invited, int RewardLevel, Reward InviterReward, Reward InviteeReward,
    int MaxRewarded, int RewardedCount, string? InvitedBy);

public sealed record PrivacyDto(ProfileVisibility Visibility, bool ShowOnline, FeedSharing Sharing);

public sealed record PrivacyUpdate(bool ShowOnline, FeedSharing Sharing);

public sealed record InviteLookupDto(string Code, string UserName);
