using AwakenFit.Domain;
using AwakenFit.Domain.Sessions;

namespace AwakenFit.Tests.Domain;

public class UserSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rotation_keeps_previous_hash_for_reuse_detection()
    {
        var s = UserSession.Start(Guid.NewGuid(), "h1", Now, TimeSpan.FromDays(30), "Chrome · Windows", "web", null);
        s.Rotate("h2", Now.AddHours(1), TimeSpan.FromDays(30));
        Assert.Equal("h2", s.RefreshTokenHash);
        Assert.Equal("h1", s.PreviousRefreshTokenHash);
        Assert.Equal(Now.AddHours(1).AddDays(30), s.ExpiresAt);
    }

    [Fact]
    public void Revoked_or_expired_sessions_are_inactive()
    {
        var s = UserSession.Start(Guid.NewGuid(), "h", Now, TimeSpan.FromDays(1), "x", "web", null);
        Assert.True(s.IsActive(Now));
        Assert.False(s.IsActive(Now.AddDays(2)));

        s.Revoke(Now, "logout");
        Assert.False(s.IsActive(Now));
        Assert.Throws<DomainException>(() => s.Rotate("h2", Now, TimeSpan.FromDays(1)));
    }

    [Fact]
    public void Revoking_twice_keeps_the_first_reason()
    {
        var s = UserSession.Start(Guid.NewGuid(), "h", Now, TimeSpan.FromDays(1), "x", "web", null);
        s.Revoke(Now, "logout");
        s.Revoke(Now.AddMinutes(1), "admin");
        Assert.Equal("logout", s.RevokedReason);
        Assert.Equal(Now, s.RevokedAt);
    }
}
