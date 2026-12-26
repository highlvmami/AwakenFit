using System.Security.Cryptography;

namespace AwakenFit.Domain.Social;

/// <summary>L7 — short, unambiguous invite codes (no 0/O, 1/I/L).</summary>
public static class InviteCodes
{
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const int Length = 8;

    public static string New() => string.Create(Length, 0, (span, _) =>
    {
        for (var i = 0; i < span.Length; i++) span[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
    });

    /// <summary>Upper-cases and drops spaces and dashes; returns null when it cannot be a code.</summary>
    public static string? Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var c = new string(code.Where(ch => ch is not (' ' or '-')).Select(char.ToUpperInvariant).ToArray());
        return c.Length == Length && c.All(Alphabet.Contains) ? c : null;
    }
}
