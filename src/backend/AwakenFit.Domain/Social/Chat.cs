namespace AwakenFit.Domain.Social;

public enum ConversationKind { Direct, Guild }

/// <summary>A private chat between two friends, or a guild's chat room (L4).</summary>
public class Conversation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public ConversationKind Kind { get; private set; }
    /// <summary>"low:high" user ids for direct chats, so a pair has one conversation (unique index).</summary>
    public string? DirectKey { get; private set; }
    /// <summary>L4 — the guild of a guild room.</summary>
    public Guid? GuildId { get; private set; }
    /// <summary>L4 — the guild leader (or an officer) can pin one message.</summary>
    public Guid? PinnedMessageId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastMessageAt { get; private set; }
    public List<ConversationMember> Members { get; private set; } = new();

    private Conversation() { }

    public static Conversation Direct(Guid a, Guid b, DateTimeOffset now)
    {
        var c = new Conversation { Kind = ConversationKind.Direct, DirectKey = DirectKeyOf(a, b), CreatedAt = now, LastMessageAt = now };
        c.Members.Add(ConversationMember.Create(c.Id, a, now));
        c.Members.Add(ConversationMember.Create(c.Id, b, now));
        return c;
    }

    public static Conversation ForGuild(Guid guildId, Guid founder, DateTimeOffset now)
    {
        var c = new Conversation { Kind = ConversationKind.Guild, GuildId = guildId, CreatedAt = now, LastMessageAt = now };
        c.Members.Add(ConversationMember.Create(c.Id, founder, now));
        return c;
    }

    public void Pin(Guid? messageId) => PinnedMessageId = messageId;

    public static string DirectKeyOf(Guid a, Guid b)
    {
        var (low, high) = Friendship.Pair(a, b);
        return $"{low:N}:{high:N}";
    }

    public void Touch(DateTimeOffset at)
    {
        if (at > LastMessageAt) LastMessageAt = at;
    }
}

public class ConversationMember
{
    public Guid ConversationId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
    /// <summary>Read receipt: everything sent up to this moment has been seen.</summary>
    public DateTimeOffset? LastReadAt { get; private set; }

    private ConversationMember() { }

    public static ConversationMember Create(Guid conversationId, Guid userId, DateTimeOffset now) =>
        new() { ConversationId = conversationId, UserId = userId, JoinedAt = now };

    public bool MarkRead(DateTimeOffset upTo)
    {
        if (LastReadAt is { } r && r >= upTo) return false;
        LastReadAt = upTo;
        return true;
    }
}

/// <summary>
/// A chat message. The text is stored encrypted (AES-256-GCM, a random nonce per message); <see cref="KeyVersion"/> says which
/// server key encrypted it, so keys can be rotated without re-encrypting old messages. This is not end-to-end encryption:
/// the server holds the keys and moderators can read reported conversations (spec §9).
/// </summary>
public class ChatMessage
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ConversationId { get; private set; }
    public Guid SenderId { get; private set; }
    public byte[] Cipher { get; private set; } = [];
    public byte[] Nonce { get; private set; } = [];
    public byte[] Tag { get; private set; } = [];
    public int KeyVersion { get; private set; }
    public DateTimeOffset SentAt { get; private set; }
    /// <summary>Removed by a moderator; the text is wiped.</summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    private ChatMessage() { }

    public static ChatMessage Create(Guid conversationId, Guid senderId, EncryptedText text, DateTimeOffset now) => new()
    {
        ConversationId = conversationId, SenderId = senderId, Cipher = text.Cipher, Nonce = text.Nonce, Tag = text.Tag,
        KeyVersion = text.KeyVersion, SentAt = now,
    };

    public void Remove(DateTimeOffset now)
    {
        RemovedAt ??= now;
        Cipher = [];
        Tag = [];
    }

    public EncryptedText Encrypted => new(Cipher, Nonce, Tag, KeyVersion);
}

public sealed record EncryptedText(byte[] Cipher, byte[] Nonce, byte[] Tag, int KeyVersion);

public enum ReportStatus { Open, Actioned, Dismissed }

/// <summary>A user's report of a chat message; lands in the moderation queue.</summary>
public class MessageReport
{
    public const int MaxNoteLength = 500;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid MessageId { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid ReporterId { get; private set; }
    public Guid ReportedUserId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? Note { get; private set; }
    public ReportStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? ResolvedBy { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public string? Resolution { get; private set; }

    private MessageReport() { }

    public static MessageReport Create(ChatMessage message, Guid reporter, string reason, string? note, DateTimeOffset now)
    {
        if (message.SenderId == reporter) throw new DomainException("You cannot report your own message", "REPORT_SELF");
        var n = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (n is { Length: > MaxNoteLength }) throw new DomainException($"Note must be at most {MaxNoteLength} characters", "REPORT_INVALID");
        return new MessageReport
        {
            MessageId = message.Id, ConversationId = message.ConversationId, ReporterId = reporter, ReportedUserId = message.SenderId,
            Reason = reason, Note = n, Status = ReportStatus.Open, CreatedAt = now,
        };
    }

    public void Resolve(ReportStatus status, Guid by, string? resolution, DateTimeOffset now)
    {
        if (status == ReportStatus.Open) throw new DomainException("Choose actioned or dismissed", "REPORT_INVALID");
        Status = status;
        ResolvedBy = by;
        ResolvedAt = now;
        Resolution = string.IsNullOrWhiteSpace(resolution) ? null : resolution.Trim()[..Math.Min(resolution.Trim().Length, 500)];
    }
}
