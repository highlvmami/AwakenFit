namespace AwakenFit.Application.Sessions;

/// <summary>Turns a User-Agent into a short label like "Chrome · Android". Deliberately simple (no UA database).</summary>
public static class DeviceDescriber
{
    public static string Describe(string? userAgent, string? clientDeviceName)
    {
        if (!string.IsNullOrWhiteSpace(clientDeviceName)) return clientDeviceName.Trim();
        if (string.IsNullOrWhiteSpace(userAgent)) return "Unknown";

        var ua = userAgent;
        var browser =
            ua.Contains("Edg/") ? "Edge" :
            ua.Contains("OPR/") ? "Opera" :
            ua.Contains("SamsungBrowser") ? "Samsung Internet" :
            ua.Contains("Firefox/") ? "Firefox" :
            ua.Contains("Chrome/") ? "Chrome" :
            ua.Contains("Safari/") ? "Safari" : "Browser";

        var os =
            ua.Contains("Android") ? "Android" :
            ua.Contains("iPhone") || ua.Contains("iPad") ? "iOS" :
            ua.Contains("Windows") ? "Windows" :
            ua.Contains("Mac OS X") ? "macOS" :
            ua.Contains("Linux") ? "Linux" : "Unknown OS";

        return $"{browser} · {os}";
    }

    public static string NormalizePlatform(string? platform) => platform?.Trim().ToLowerInvariant() switch
    {
        "android" => "android",
        "ios" => "ios",
        _ => "web",
    };
}
