using System.Security.Cryptography;
using System.Text;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Social;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Infrastructure.Social;

/// <summary>
/// Chat encryption at rest (spec §9): AES-256-GCM with a random 96-bit nonce per message.
/// Keys come from configuration, never from the repository: <c>Chat:Keys:{version}</c> holds a secret (any string, at least 32
/// characters), stretched to 256 bits with HKDF-SHA256, and <c>Chat:ActiveKeyVersion</c> picks the key for new messages.
/// Old versions stay listed so earlier messages still decrypt (key rotation). Without any configured key, version 0 is derived
/// from the JWT signing key so development works; production sets its own keys.
/// </summary>
public sealed class AesGcmMessageCipher : IMessageCipher
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly Dictionary<int, byte[]> _keys = new();

    public int ActiveKeyVersion { get; }

    public AesGcmMessageCipher(IConfiguration config, ILogger<AesGcmMessageCipher> log)
    {
        foreach (var child in config.GetSection("Chat:Keys").GetChildren())
        {
            if (!int.TryParse(child.Key, out var version) || version < 1) throw new InvalidOperationException("Chat:Keys entries must be numbered from 1");
            var secret = child.Value ?? "";
            if (secret.Length == 0) continue; // an empty variable (docker-compose default) means "not set"
            if (secret.Length < 32) throw new InvalidOperationException($"Chat:Keys:{version} must be at least 32 characters");
            _keys[version] = Derive(secret, $"awakenfit-chat-v{version}");
        }
        var jwt = config["Jwt:SigningKey"];
        if (!string.IsNullOrEmpty(jwt)) _keys[0] = Derive(jwt, "awakenfit-chat-fallback");

        ActiveKeyVersion = config.GetValue<int?>("Chat:ActiveKeyVersion") ?? (_keys.Keys.Where(k => k > 0).DefaultIfEmpty(0).Max());
        if (!_keys.ContainsKey(ActiveKeyVersion)) throw new InvalidOperationException($"Chat key version {ActiveKeyVersion} is not configured");
        if (ActiveKeyVersion == 0) log.LogWarning("Chat messages use the fallback key derived from the JWT key; set Chat__Keys__1 in production");
    }

    private static byte[] Derive(string secret, string info) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret), 32, salt: Encoding.UTF8.GetBytes("awakenfit"), info: Encoding.UTF8.GetBytes(info));

    public EncryptedText Encrypt(string text)
    {
        var plain = Encoding.UTF8.GetBytes(text);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        using var aes = new AesGcm(_keys[ActiveKeyVersion], TagSize);
        aes.Encrypt(nonce, plain, cipher, tag, AssociatedData(ActiveKeyVersion));
        return new EncryptedText(cipher, nonce, tag, ActiveKeyVersion);
    }

    public string Decrypt(EncryptedText e)
    {
        if (!_keys.TryGetValue(e.KeyVersion, out var key)) throw new InvalidOperationException($"Chat key version {e.KeyVersion} is missing");
        var plain = new byte[e.Cipher.Length];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(e.Nonce, e.Cipher, e.Tag, plain, AssociatedData(e.KeyVersion));
        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>The key version is authenticated, so a row cannot be relabelled to another key.</summary>
    private static byte[] AssociatedData(int version) => Encoding.ASCII.GetBytes($"awakenfit-chat:{version}");
}
