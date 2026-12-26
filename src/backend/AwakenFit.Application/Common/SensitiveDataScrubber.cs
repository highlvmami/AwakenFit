using System.Text.RegularExpressions;

namespace AwakenFit.Application.Common;

/// <summary>
/// O4 — removes secrets from text before it is logged or stored: bearer tokens, JWTs,
/// password/token/secret JSON or query fields, and e-mail addresses.
/// </summary>
public static partial class SensitiveDataScrubber
{
    public const string Mask = "[REDACTED]";

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-_\.=]+", RegexOptions.IgnoreCase)]
    private static partial Regex BearerRegex();

    [GeneratedRegex(@"eyJ[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+")]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"(""?(?:password|newPassword|currentPassword|token|refreshToken|accessToken|idToken|secret|apiKey|content|message_body)""?\s*[:=]\s*)(""[^""]*""|[^&\s,}]+)", RegexOptions.IgnoreCase)]
    private static partial Regex KeyValueRegex();

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailRegex();

    public static string? Scrub(string? input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var s = BearerRegex().Replace(input, "Bearer " + Mask);
        s = JwtRegex().Replace(s, Mask);
        s = KeyValueRegex().Replace(s, m => m.Groups[1].Value + Mask);
        s = EmailRegex().Replace(s, "[EMAIL]");
        return s;
    }
}
