using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using AwakenFit.Domain;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Social;
using AwakenFit.Infrastructure.Social;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AwakenFit.Tests.Domain;

public sealed class SocialDomainTests
{
    private static readonly ProfanityFilter Filter = new(new ProfanitySettings());

    [Theory]
    [InlineData("SALAK", "salak")]
    [InlineData("s4l4k", "salak")]
    [InlineData("Şerefsiz", "serefsiz")]
    [InlineData("İBNE", "ibne")]
    [InlineData("siiiiik", "sik")]
    [InlineData("f.u.c.k", "fuck")]
    public void Normalize_folds_turkish_letters_lookalikes_and_repeats(string input, string expected) =>
        Assert.Equal(expected, ProfanityFilter.Normalize(input));

    [Fact]
    public void Chat_text_is_masked_word_by_word_and_clean_words_survive()
    {
        Assert.Equal("sen bir ***** mısın", Filter.Mask("sen bir salak mısın"));
        Assert.Equal("******** gibi", Filter.Mask("salaksın gibi"));
        Assert.Equal("what the ****", Filter.Mask("what the fuck"));
        // Look-alike spelling is caught too.
        Assert.Equal("****** dedi", Filter.Mask("s4l4k! dedi"));
        // Exact words do not catch longer innocent words; prefixes do not reach into unrelated ones.
        Assert.Equal("malzeme ve picnic, ama sikayet", Filter.Mask("malzeme ve picnic, ama sikayet"));
        Assert.False(Filter.ContainsProfanity("Bugün 5 km koştum, harika!"));
    }

    [Theory]
    [InlineData("xXsalakXx", true)]
    [InlineData("big_fuck_99", true)]
    [InlineData("orospucocugu", true)]
    [InlineData("Aminah", false)]
    [InlineData("ShadowHunter", false)]
    [InlineData("picnic_master", false)]
    public void Offensive_names_are_found_inside_names(string name, bool offensive) =>
        Assert.Equal(offensive, Filter.IsOffensiveName(name));

    [Fact]
    public void A_disabled_filter_lets_everything_through()
    {
        var off = new ProfanityFilter(new ProfanitySettings { Enabled = false });
        Assert.Equal("salak", off.Mask("salak"));
        Assert.False(off.IsOffensiveName("salak"));
    }

    [Fact]
    public void A_friendship_pair_is_ordered_and_only_the_receiver_accepts()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var f = Friendship.Request(a, b, DateTimeOffset.UtcNow);
        Assert.Equal(Friendship.Pair(b, a), (f.UserLow, f.UserHigh));
        Assert.Equal(FriendshipStatus.Pending, f.Status);
        Assert.Equal("FRIEND_NOT_RECEIVER", Assert.Throws<DomainException>(() => f.Accept(a, DateTimeOffset.UtcNow)).Code);
        f.Accept(b, DateTimeOffset.UtcNow);
        Assert.Equal(FriendshipStatus.Accepted, f.Status);
        Assert.Equal(b, f.Other(a));
        Assert.Equal("FRIEND_SELF", Assert.Throws<DomainException>(() => Friendship.Request(a, a, DateTimeOffset.UtcNow)).Code);
        Assert.Equal(Conversation.DirectKeyOf(a, b), Conversation.DirectKeyOf(b, a));
    }

    [Fact]
    public void Invite_codes_are_unambiguous_and_normalize()
    {
        var code = InviteCodes.New();
        Assert.Equal(InviteCodes.Length, code.Length);
        Assert.DoesNotContain(code, c => c is '0' or 'O' or '1' or 'I' or 'L');
        Assert.Equal(code, InviteCodes.Normalize(code.ToLowerInvariant().Insert(4, "-")));
        Assert.Null(InviteCodes.Normalize("ABC"));
        Assert.Null(InviteCodes.Normalize("O0O0O0O0"));
    }

    [Theory]
    [InlineData(23, 23, 8, true)]
    [InlineData(2, 23, 8, true)]
    [InlineData(8, 23, 8, false)]
    [InlineData(12, 23, 8, false)]
    [InlineData(14, 13, 15, true)]
    [InlineData(15, 13, 15, false)]
    [InlineData(10, 9, 9, false)]
    public void Quiet_hours_wrap_past_midnight(int hour, int from, int until, bool quiet) =>
        Assert.Equal(quiet, QuietHours.IsQuiet(hour, from, until));

    [Fact]
    public void A_push_during_quiet_hours_waits_until_they_end()
    {
        Assert.Equal(new DateTime(2026, 12, 8, 8, 0, 0), QuietHours.NextAllowed(new DateTime(2026, 12, 7, 23, 30, 0), 23, 8));
        Assert.Equal(new DateTime(2026, 12, 8, 8, 0, 0), QuietHours.NextAllowed(new DateTime(2026, 12, 8, 3, 0, 0), 23, 8));
        var noon = new DateTime(2026, 12, 8, 12, 0, 0);
        Assert.Equal(noon, QuietHours.NextAllowed(noon, 23, 8));
    }

    [Fact]
    public void The_habit_hour_is_the_most_common_start_hour_and_the_reminder_comes_an_hour_earlier()
    {
        Assert.Null(HabitHour.From([18, 19], 3));
        Assert.Equal(18, HabitHour.From([7, 18, 18, 19, 18, 7], 3));
        Assert.Equal(7, HabitHour.From([7, 18, 7, 18], 3)); // tie → earlier hour
        Assert.Equal(17, HabitHour.ReminderHour(18));
        Assert.Equal(23, HabitHour.ReminderHour(0));
    }

    [Fact]
    public void Notification_preferences_reject_unknown_types_and_bad_hours()
    {
        Assert.Throws<DomainException>(() => new NotificationPreferences { Muted = ["nope"] }.Validate());
        Assert.Throws<DomainException>(() => new NotificationPreferences { QuietFrom = 24 }.Validate());
        var p = new NotificationPreferences { Muted = [NotificationTypes.Message] };
        p.Validate();
        Assert.False(p.Wants(NotificationTypes.Message));
        Assert.True(p.Wants(NotificationTypes.FriendRequest));
    }

    [Fact]
    public void Feed_sharing_maps_kinds_to_switches()
    {
        var s = new FeedSharing { Records = false, Combat = false };
        Assert.True(s.Shares(FeedKinds.Workout));
        Assert.False(s.Shares(FeedKinds.Record));
        Assert.False(s.Shares(FeedKinds.RankUp));
        Assert.False(s.Shares(FeedKinds.Boss));
        Assert.False(s.Shares("unknown"));
    }

    private static AesGcmMessageCipher Cipher(Dictionary<string, string?> values) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(values).Build(), NullLogger<AesGcmMessageCipher>.Instance);

    [Fact]
    public void Chat_text_is_encrypted_with_a_fresh_nonce_and_old_keys_still_decrypt_after_rotation()
    {
        var v1 = Cipher(new() { ["Chat:Keys:1"] = new string('a', 40) });
        var a = v1.Encrypt("Merhaba avcı! 💪");
        var b = v1.Encrypt("Merhaba avcı! 💪");
        Assert.Equal(1, a.KeyVersion);
        Assert.NotEqual(a.Nonce, b.Nonce);
        Assert.NotEqual(a.Cipher, b.Cipher);
        Assert.DoesNotContain("Merhaba", Encoding.UTF8.GetString(a.Cipher));
        Assert.Equal("Merhaba avcı! 💪", v1.Decrypt(a));

        // Rotation: key 2 is active, key 1 stays configured for old rows.
        var rotated = Cipher(new() { ["Chat:Keys:1"] = new string('a', 40), ["Chat:Keys:2"] = new string('b', 40), ["Chat:ActiveKeyVersion"] = "2" });
        Assert.Equal(2, rotated.Encrypt("x").KeyVersion);
        Assert.Equal("Merhaba avcı! 💪", rotated.Decrypt(a));

        // Tampering is detected, and a row cannot be relabelled to another key version.
        var tampered = a with { Cipher = a.Cipher.ToArray() };
        tampered.Cipher[0] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => v1.Decrypt(tampered));
        Assert.ThrowsAny<Exception>(() => rotated.Decrypt(a with { KeyVersion = 2 }));
        Assert.Throws<InvalidOperationException>(() => Cipher(new() { ["Chat:Keys:1"] = "short" }));
    }

    [Fact]
    public void Web_push_payload_follows_rfc8291_and_the_browser_side_can_decrypt_it()
    {
        // The browser's key pair and auth secret (what PushManager.subscribe returns).
        using var ua = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = ua.ExportParameters(false).Q;
        var uaPublic = new byte[] { 4 }.Concat(q.X!).Concat(q.Y!).ToArray();
        var auth = RandomNumberGenerator.GetBytes(16);
        var plaintext = Encoding.UTF8.GetBytes("{\"title\":\"[SİSTEM]\",\"body\":\"Merhaba\"}");

        var body = WebPushSender.Encrypt(plaintext, uaPublic, auth);

        // Decrypt as a browser would.
        var salt = body[..16];
        Assert.Equal(4096u, BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(16, 4)));
        var idLen = body[20];
        Assert.Equal(65, idLen);
        var asPublic = body[21..(21 + idLen)];
        using var server = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = asPublic[1..33], Y = asPublic[33..65] },
        });
        var secret = ua.DeriveRawSecretAgreement(server.PublicKey);
        var keyInfo = Encoding.ASCII.GetBytes("WebPush: info\0").Concat(uaPublic).Concat(asPublic).ToArray();
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, auth, keyInfo);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));
        var record = body[(21 + idLen)..];
        var plain = new byte[record.Length - 16];
        using (var aes = new AesGcm(cek, 16)) aes.Decrypt(nonce, record[..^16], record[^16..], plain);
        Assert.Equal(2, plain[^1]); // last-record delimiter
        Assert.Equal(plaintext, plain[..^1]);
    }
}
