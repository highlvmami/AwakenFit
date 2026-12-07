using System.Security.Cryptography;
using System.Text;
using AwakenFit.Application.Body;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Infrastructure.Privacy;

/// <summary>
/// F2 — progress photos at rest: AES-256-GCM, random 96-bit nonce per file, the photo id and key version authenticated as
/// associated data. Keys come from <c>Privacy:Keys:{version}</c> (at least 32 characters, stretched with HKDF) and
/// <c>Privacy:ActiveKeyVersion</c>; old versions stay listed for rotation. Without a configured key, version 0 is derived
/// from the JWT signing key (development only).
/// </summary>
public sealed class AesGcmBlobCipher : IBlobCipher
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly Dictionary<int, byte[]> _keys = new();
    private readonly int _active;

    public AesGcmBlobCipher(IConfiguration config, ILogger<AesGcmBlobCipher> log)
    {
        foreach (var child in config.GetSection("Privacy:Keys").GetChildren())
        {
            if (!int.TryParse(child.Key, out var version) || version < 1) throw new InvalidOperationException("Privacy:Keys entries must be numbered from 1");
            var secret = child.Value ?? "";
            if (secret.Length == 0) continue;
            if (secret.Length < 32) throw new InvalidOperationException($"Privacy:Keys:{version} must be at least 32 characters");
            _keys[version] = Derive(secret, $"awakenfit-privacy-v{version}");
        }
        var jwt = config["Jwt:SigningKey"];
        if (!string.IsNullOrEmpty(jwt)) _keys[0] = Derive(jwt, "awakenfit-privacy-fallback");
        _active = config.GetValue<int?>("Privacy:ActiveKeyVersion") ?? _keys.Keys.Where(k => k > 0).DefaultIfEmpty(0).Max();
        if (!_keys.ContainsKey(_active)) throw new InvalidOperationException($"Privacy key version {_active} is not configured");
        if (_active == 0) log.LogWarning("Progress photos use the fallback key derived from the JWT key; set Privacy__Keys__1 in production");
    }

    private static byte[] Derive(string secret, string info) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret), 32, salt: Encoding.UTF8.GetBytes("awakenfit"), info: Encoding.UTF8.GetBytes(info));

    public EncryptedBlob Encrypt(byte[] plain, string context)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        using var aes = new AesGcm(_keys[_active], TagSize);
        aes.Encrypt(nonce, plain, cipher, tag, Associated(context, _active));
        return new EncryptedBlob(cipher, nonce, tag, _active);
    }

    public byte[] Decrypt(EncryptedBlob blob, string context)
    {
        if (!_keys.TryGetValue(blob.KeyVersion, out var key)) throw new InvalidOperationException($"Privacy key version {blob.KeyVersion} is missing");
        var plain = new byte[blob.Cipher.Length];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(blob.Nonce, blob.Cipher, blob.Tag, plain, Associated(context, blob.KeyVersion));
        return plain;
    }

    private static byte[] Associated(string context, int version) => Encoding.UTF8.GetBytes($"{context}:{version}");
}
