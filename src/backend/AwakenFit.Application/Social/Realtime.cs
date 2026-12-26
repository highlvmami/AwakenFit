using System.Collections.Concurrent;
using AwakenFit.Domain.Social;

namespace AwakenFit.Application.Social;

/// <summary>Pushes events to connected clients (SignalR in the API layer).</summary>
public interface IRealtime
{
    Task ToUserAsync(Guid userId, string eventName, object payload, CancellationToken ct = default);
    Task ToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken ct = default);
    /// <summary>J7 — server-wide broadcasts (the world boss HP bar).</summary>
    Task ToAllAsync(string eventName, object payload, CancellationToken ct = default);
}

/// <summary>Event names the web client listens to.</summary>
public static class RealtimeEvents
{
    public const string Message = "message";
    public const string Read = "read";
    public const string Typing = "typing";
    public const string Presence = "presence";
    public const string Notification = "notification";
    /// <summary>Stage 13 — a new announcement banner (P1) and support ticket updates (P4).</summary>
    public const string Announcement = "announcement";
    public const string Support = "support";
    public const string Friends = "friends";
    /// <summary>Stage 10 — guild changes and live raid / world boss HP.</summary>
    public const string Guild = "guild";
    public const string Raid = "raid";
    public const string WorldBoss = "world-boss";
    public const string Challenge = "challenge";
}

/// <summary>Encrypts chat text at rest (AES-256-GCM with versioned server keys).</summary>
public interface IMessageCipher
{
    EncryptedText Encrypt(string text);
    string Decrypt(EncryptedText text);
    int ActiveKeyVersion { get; }
}

public enum PresenceStatus { Offline, Online, Training }

public sealed record PresenceState(PresenceStatus Status, DateTimeOffset? LastSeen);

/// <summary>
/// L8 — who is connected right now. Kept in memory: a single API instance serves the app; with several instances this would
/// move to a shared store (Redis backplane).
/// </summary>
public interface IPresenceTracker
{
    /// <summary>Returns true when this is the user's first open connection (they just came online).</summary>
    bool Connected(Guid userId, string connectionId);
    /// <summary>Returns true when the user's last connection closed.</summary>
    bool Disconnected(Guid userId, string connectionId);
    /// <summary>Returns true when the status changed.</summary>
    bool SetTraining(Guid userId, bool training);
    bool IsOnline(Guid userId);
    PresenceStatus StatusOf(Guid userId);
    int OnlineCount { get; }
}

public sealed class PresenceTracker : IPresenceTracker
{
    private sealed class Entry
    {
        public readonly HashSet<string> Connections = new();
        public bool Training;
    }

    private readonly ConcurrentDictionary<Guid, Entry> _users = new();

    public bool Connected(Guid userId, string connectionId)
    {
        var e = _users.GetOrAdd(userId, _ => new Entry());
        lock (e)
        {
            e.Connections.Add(connectionId);
            return e.Connections.Count == 1;
        }
    }

    public bool Disconnected(Guid userId, string connectionId)
    {
        if (!_users.TryGetValue(userId, out var e)) return false;
        lock (e)
        {
            e.Connections.Remove(connectionId);
            if (e.Connections.Count > 0) return false;
            _users.TryRemove(userId, out _);
            return true;
        }
    }

    public bool SetTraining(Guid userId, bool training)
    {
        if (!_users.TryGetValue(userId, out var e)) return false;
        lock (e)
        {
            if (e.Training == training) return false;
            e.Training = training;
            return true;
        }
    }

    public bool IsOnline(Guid userId) => _users.ContainsKey(userId);

    public PresenceStatus StatusOf(Guid userId) =>
        _users.TryGetValue(userId, out var e) ? (e.Training ? PresenceStatus.Training : PresenceStatus.Online) : PresenceStatus.Offline;

    public int OnlineCount => _users.Count;
}

/// <summary>Sends nothing; used when no realtime transport is registered (tests of single services).</summary>
public sealed class NullRealtime : IRealtime
{
    public Task ToUserAsync(Guid userId, string eventName, object payload, CancellationToken ct = default) => Task.CompletedTask;
    public Task ToUsersAsync(IEnumerable<Guid> userIds, string eventName, object payload, CancellationToken ct = default) => Task.CompletedTask;
    public Task ToAllAsync(string eventName, object payload, CancellationToken ct = default) => Task.CompletedTask;
}
