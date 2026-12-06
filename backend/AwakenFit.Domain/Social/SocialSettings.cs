using AwakenFit.Domain.Motivation;

namespace AwakenFit.Domain.Social;

/// <summary>Admin-editable numbers of the social features (Stage 9).</summary>
public sealed class SocialSettings
{
    public const string SettingKey = "social";

    public int MaxFriends { get; init; } = 300;
    public int MaxPendingRequests { get; init; } = 50;

    /// <summary>L7 — the invited user must reach this level before either side is rewarded (fake-account abuse).</summary>
    public int InviteRewardLevel { get; init; } = 5;
    public int MaxRewardedInvites { get; init; } = 20;
    public Reward InviterReward { get; init; } = new() { Gold = 300, Diamonds = 10, Stats = new() { ["CHA"] = 6 } };
    public Reward InviteeReward { get; init; } = new() { Gold = 200, Diamonds = 5 };

    public int MaxMessageLength { get; init; } = 1000;
    public int MessagesPerMinute { get; init; } = 30;
    public int MessagePageSize { get; init; } = 40;

    /// <summary>D6 — reactions a friend can leave on a feed item.</summary>
    public List<string> Reactions { get; init; } = ["congrats", "fire", "strong", "clap"];
    public int FeedPageSize { get; init; } = 20;

    /// <summary>Reasons offered when a message is reported.</summary>
    public List<string> ReportReasons { get; init; } = ["spam", "harassment", "hate", "sexual", "other"];

    public void Validate()
    {
        void Range(string name, double v, double min, double max)
        {
            if (double.IsNaN(v) || v < min || v > max) throw new DomainException($"{name} must be between {min} and {max}", "SOCIAL_INVALID");
        }
        Range(nameof(MaxFriends), MaxFriends, 1, 5000);
        Range(nameof(MaxPendingRequests), MaxPendingRequests, 1, 1000);
        Range(nameof(InviteRewardLevel), InviteRewardLevel, 1, 1000);
        Range(nameof(MaxRewardedInvites), MaxRewardedInvites, 0, 1000);
        Range(nameof(MaxMessageLength), MaxMessageLength, 10, 4000);
        Range(nameof(MessagesPerMinute), MessagesPerMinute, 1, 600);
        Range(nameof(MessagePageSize), MessagePageSize, 5, 200);
        Range(nameof(FeedPageSize), FeedPageSize, 5, 100);
        InviterReward.Validate("inviterReward");
        InviteeReward.Validate("inviteeReward");
        if (Reactions.Count is < 1 or > 10 || Reactions.Any(r => !Keys.IsValid(r)) || Reactions.Distinct().Count() != Reactions.Count)
            throw new DomainException("1-10 distinct reaction keys", "SOCIAL_INVALID");
        if (ReportReasons.Count is < 1 or > 15 || ReportReasons.Any(r => !Keys.IsValid(r)))
            throw new DomainException("1-15 report reason keys", "SOCIAL_INVALID");
    }

    private static class Keys
    {
        public static bool IsValid(string k) => k.Length is >= 2 and <= 24 && k.All(c => c is >= 'a' and <= 'z' or '-' or '_');
    }
}
