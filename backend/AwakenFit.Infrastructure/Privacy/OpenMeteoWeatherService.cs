using System.Globalization;
using System.Text.Json;
using AwakenFit.Application.Workouts;
using AwakenFit.Domain.Workouts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Infrastructure.Privacy;

/// <summary>
/// I11 — hourly weather from Open-Meteo (free, no API key). The forecast API also serves the past 92 days, which covers how
/// far back a workout can be logged. The coordinates (rounded to ~1 km) go only into this request and are not logged or
/// stored. Failures return null: a missing weather bonus never blocks saving a workout. <c>Weather:Enabled=false</c>
/// switches the lookup off (tests, offline demos).
/// </summary>
public sealed class OpenMeteoWeatherService(IHttpClientFactory http, IConfiguration config, ILogger<OpenMeteoWeatherService> log) : IWeatherService
{
    public const string ClientName = "open-meteo";

    public async Task<WeatherSnapshot?> GetAsync(double lat, double lng, DateTimeOffset at, CancellationToken ct = default)
    {
        if (!config.GetValue("Weather:Enabled", true)) return null;
        var daysBack = Math.Clamp((int)Math.Ceiling((DateTimeOffset.UtcNow - at).TotalDays) + 1, 1, 92);
        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={lat:0.00}&longitude={lng:0.00}&hourly=temperature_2m,precipitation,weather_code,wind_speed_10m&past_days={daysBack}&forecast_days=1&timezone=UTC");
        try
        {
            using var res = await http.CreateClient(ClientName).GetAsync(url, ct);
            if (!res.IsSuccessStatusCode)
            {
                log.LogWarning("Weather lookup failed: {Status}", (int)res.StatusCode);
                return null;
            }
            await using var body = await res.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(body, cancellationToken: ct);
            return Pick(doc.RootElement.GetProperty("hourly"), at);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            log.LogWarning("Weather lookup failed: {Error}", e.GetType().Name);
            return null;
        }
    }

    /// <summary>The hour closest to <paramref name="at"/>.</summary>
    public static WeatherSnapshot? Pick(JsonElement hourly, DateTimeOffset at)
    {
        var times = hourly.GetProperty("time").EnumerateArray()
            .Select(t => DateTimeOffset.ParseExact(t.GetString()! + "Z", "yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal))
            .ToList();
        if (times.Count == 0) return null;
        var i = times.Select((t, idx) => (Gap: Math.Abs((t - at).TotalMinutes), idx)).MinBy(x => x.Gap).idx;
        if (Math.Abs((times[i] - at).TotalMinutes) > 90) return null;
        static double At(JsonElement arr, int idx) => arr[idx].ValueKind == JsonValueKind.Number ? arr[idx].GetDouble() : 0;
        return new WeatherSnapshot(
            (int)At(hourly.GetProperty("weather_code"), i),
            Math.Round(At(hourly.GetProperty("temperature_2m"), i), 1),
            Math.Round(At(hourly.GetProperty("precipitation"), i), 1),
            Math.Round(At(hourly.GetProperty("wind_speed_10m"), i), 1),
            times[i]);
    }
}
