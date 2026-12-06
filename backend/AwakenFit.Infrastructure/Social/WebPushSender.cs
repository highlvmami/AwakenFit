using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Infrastructure.Social;

/// <summary>
/// Web Push without a third-party library: the payload is encrypted with RFC 8291 (aes128gcm, ECDH P-256 + HKDF) and the request
/// is signed with a VAPID JWT (RFC 8292, ES256). VAPID keys come from <c>Push:PublicKey</c> / <c>Push:PrivateKey</c>; when they
/// are not configured a pair is generated once and kept in the database (never in the repository).
/// </summary>
public sealed class WebPushSender(IHttpClientFactory http, IConfiguration config, ILogger<WebPushSender> log) : IPushSender
{
    public const string SettingKey = "push.vapid";
    private sealed record VapidKeys(string PublicKey, string PrivateKey);

    private VapidKeys? _keys;
    private string Subject => config["Push:Subject"] is { Length: > 0 } s ? s : "https://awakenfit.onrender.com";

    public string? PublicKey => _keys?.PublicKey;

    /// <summary>Loads or creates the VAPID keys; called once at startup.</summary>
    public async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        if (config["Push:PublicKey"] is { Length: > 0 } pub && config["Push:PrivateKey"] is { Length: > 0 } priv)
        {
            _keys = new VapidKeys(pub, priv);
            return;
        }
        using var scope = services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISystemSettingsService>();
        var stored = await settings.GetInternalAsync<VapidKeys>(SettingKey, ct);
        if (stored is null)
        {
            stored = Generate();
            await settings.SetInternalAsync(SettingKey, stored, ct);
            log.LogInformation("Generated Web Push VAPID keys");
        }
        _keys = stored;
    }

    private static VapidKeys Generate()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ec.ExportParameters(true);
        return new VapidKeys(B64(Uncompressed(p.Q)), B64(p.D!));
    }

    public async Task<PushResult> SendAsync(PushSubscription sub, PushMessage message, CancellationToken ct = default)
    {
        if (_keys is null) return PushResult.Failed;
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { title = message.Title, body = message.Body, link = message.Link, tag = message.Tag },
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var body = Encrypt(payload, Unb64(sub.P256dh), Unb64(sub.Auth));
            var endpoint = new Uri(sub.Endpoint);
            using var req = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
            req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            req.Content.Headers.ContentEncoding.Add("aes128gcm");
            req.Headers.Add("TTL", "86400");
            req.Headers.Add("Urgency", "normal");
            req.Headers.TryAddWithoutValidation("Authorization", $"vapid t={VapidJwt(endpoint)}, k={_keys.PublicKey}");
            using var res = await http.CreateClient("webpush").SendAsync(req, ct);
            if (res.IsSuccessStatusCode) return PushResult.Sent;
            if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return PushResult.Gone;
            log.LogWarning("Push to {Host} failed with {Status}", endpoint.Host, (int)res.StatusCode);
            return PushResult.Failed;
        }
        catch (Exception e) when (e is HttpRequestException or CryptographicException or FormatException or TaskCanceledException)
        {
            log.LogWarning(e, "Push failed");
            return PushResult.Failed;
        }
    }

    private string VapidJwt(Uri endpoint)
    {
        var header = B64(Encoding.UTF8.GetBytes("{\"typ\":\"JWT\",\"alg\":\"ES256\"}"));
        var claims = B64(JsonSerializer.SerializeToUtf8Bytes(new
        {
            aud = $"{endpoint.Scheme}://{endpoint.Authority}",
            exp = DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds(),
            sub = Subject,
        }));
        var unsigned = $"{header}.{claims}";
        var pub = Unb64(_keys!.PublicKey);
        using var ec = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Unb64(_keys.PrivateKey),
            Q = new ECPoint { X = pub[1..33], Y = pub[33..65] },
        });
        var sig = ec.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{unsigned}.{B64(sig)}";
    }

    /// <summary>RFC 8291 message encryption: one record, aes128gcm content coding.</summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] uaPublic, byte[] authSecret, byte[]? salt = null, ECDiffieHellman? serverKey = null)
    {
        if (uaPublic.Length != 65 || uaPublic[0] != 4) throw new CryptographicException("Bad p256dh key");
        salt ??= RandomNumberGenerator.GetBytes(16);
        using var server = serverKey ?? ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var asPublic = Uncompressed(server.ExportParameters(false).Q);
        using var ua = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = uaPublic[1..33], Y = uaPublic[33..65] },
        });
        var ecdhSecret = server.DeriveRawSecretAgreement(ua.PublicKey);

        var keyInfo = Concat(Encoding.ASCII.GetBytes("WebPush: info\0"), uaPublic, asPublic);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdhSecret, 32, authSecret, keyInfo);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        var padded = Concat(plaintext, [0x02]); // last-record delimiter, no padding
        var cipher = new byte[padded.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(cek, 16)) aes.Encrypt(nonce, padded, cipher, tag);

        var header = new byte[16 + 4 + 1 + asPublic.Length];
        salt.CopyTo(header, 0);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(16), 4096);
        header[20] = (byte)asPublic.Length;
        asPublic.CopyTo(header, 21);
        return Concat(header, cipher, tag);
    }

    private static byte[] Uncompressed(ECPoint q) => Concat([0x04], q.X!, q.Y!);

    private static byte[] Concat(params byte[][] parts)
    {
        var result = new byte[parts.Sum(p => p.Length)];
        var o = 0;
        foreach (var p in parts)
        {
            p.CopyTo(result, o);
            o += p.Length;
        }
        return result;
    }

    public static string B64(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Unb64(string s)
    {
        var t = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(t.PadRight(t.Length + (4 - t.Length % 4) % 4, '='));
    }
}
