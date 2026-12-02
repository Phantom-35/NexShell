using System.Globalization;
using System.Text.Json;

namespace NexShell.Core;

public sealed record WeatherHour(DateTimeOffset Time, double Celsius, int Code, int? Rain);
public sealed record WeatherDay(DateOnly Date, double High, double Low, int Code, int? Rain);
public sealed record WeatherReport(WeatherPlace Place, DateTimeOffset Fetched, string Zone, double Celsius, double Feels,
    double Wind, int? Direction, int Code, WeatherHour[] Hours, WeatherDay[] Days)
{
    public bool Stale(DateTimeOffset now) => now - Fetched >= TimeSpan.FromMinutes(45);
    public bool Matches(WeatherPlace place, DateTimeOffset now) => Place == place && Fetched <= now.AddMinutes(5)
        && now - Fetched <= TimeSpan.FromDays(2) && Hours is { Length: > 0 and <= 72 } && Days is { Length: > 0 and <= 7 }
        && double.IsFinite(Celsius) && double.IsFinite(Feels) && double.IsFinite(Wind)
        && Zone is { Length: > 0 and <= 100 }
        && Hours.All(row => row is not null && double.IsFinite(row.Celsius))
        && Days.All(row => row is not null && double.IsFinite(row.Low) && double.IsFinite(row.High) && row.Low <= row.High);
}

public sealed class WidgetWeather(HttpClient client, TimeSpan? requestTimeout = null)
{
    private const int Limit = 192 * 1024;

    public async Task<WeatherPlace[]> Search(bool enabled, string query, string culture, CancellationToken token)
    {
        culture = culture == "de" ? "de" : "en";
        query = query.Trim();
        if (!enabled || query.Length is < 2 or > 80 || query.Any(char.IsControl)) return [];
        using var json = await Get($"https://geocoding-api.open-meteo.com/v1/search?count=8&language={culture}&name={Uri.EscapeDataString(query)}", token);
        if (!json.RootElement.TryGetProperty("results", out var results)) return [];
        return results.EnumerateArray().Take(8).Select(item => new WeatherPlace(
            string.Join(", ", new[] { Text(item, "name"), Text(item, "admin1"), Text(item, "country") }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)),
            Number(item, "latitude"), Number(item, "longitude"))).Where(item => item.Valid).Distinct().ToArray();
    }

    public async Task<WeatherReport?> Forecast(bool enabled, WeatherPlace? place, DateTimeOffset now, CancellationToken token)
    {
        if (!enabled || place?.Valid != true) return null;
        string uri = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={place.Latitude:F4}&longitude={place.Longitude:F4}")
            + "&current=temperature_2m,apparent_temperature,weather_code,wind_speed_10m,wind_direction_10m"
            + "&hourly=temperature_2m,weather_code,precipitation_probability"
            + "&daily=temperature_2m_max,temperature_2m_min,weather_code,precipitation_probability_max"
            + "&forecast_days=5&timezone=auto&timeformat=unixtime";
        using var json = await Get(uri, token);
        return Parse(json.RootElement, place, now);
    }

    public static WeatherReport Parse(JsonElement root, WeatherPlace place, DateTimeOffset now)
    {
        var zoneId = Text(root, "timezone");
        var zone = zoneId is { Length: > 0 and <= 100 } ? WidgetClock.FindZone(zoneId) : null;
        if (zone is null) throw new InvalidDataException("Invalid forecast time zone.");
        var current = root.GetProperty("current");
        var hourly = root.GetProperty("hourly");
        var daily = root.GetProperty("daily");
        var hours = Rows(hourly, 132).Select(i => new WeatherHour(Epoch(hourly, i), Value(hourly, "temperature_2m", i),
            Code(hourly, i), Optional(hourly, "precipitation_probability", i, 100))).Where(x => x.Time >= now.AddHours(-1)).Take(48).ToArray();
        var days = Rows(daily, 7).Select(i => new WeatherDay(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Epoch(daily, i), zone).Date),
            Value(daily, "temperature_2m_max", i), Value(daily, "temperature_2m_min", i), Code(daily, i),
            Optional(daily, "precipitation_probability_max", i, 100))).ToArray();
        var report = new WeatherReport(place, now, zone.Id, Number(current, "temperature_2m"), Number(current, "apparent_temperature"),
            Number(current, "wind_speed_10m"), Optional(current, "wind_direction_10m", null, 360), Code(current, null), hours, days);
        if (!report.Matches(place, now)) throw new InvalidDataException("Forecast is incomplete.");
        return report;
    }

    private async Task<JsonDocument> Get(string uri, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(requestTimeout ?? TimeSpan.FromSeconds(8));
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > Limit) throw new InvalidDataException("Forecast response too large.");
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var data = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(buffer, timeout.Token)) > 0)
        {
            if (data.Length + count > Limit) throw new InvalidDataException("Forecast response too large.");
            data.Write(buffer, 0, count);
        }
        data.Position = 0;
        return await JsonDocument.ParseAsync(data, new JsonDocumentOptions { MaxDepth = 16 }, timeout.Token);
    }

    private static string? Text(JsonElement node, string key) => node.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;
    private static double Number(JsonElement node, string key) => Value(node, key, null);
    private static double Value(JsonElement node, string key, int? i)
    {
        var value = node.GetProperty(key);
        if (i is int row) value = value[row];
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var number) || !double.IsFinite(number))
            throw new InvalidDataException("Invalid weather value.");
        return number;
    }
    private static int? Optional(JsonElement node, string key, int? i, int max)
    {
        if (!node.TryGetProperty(key, out var value)) return null;
        if (i is int row)
        {
            if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() <= row) return null;
            value = value[row];
        }
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number >= 0 && number <= max ? number : null;
    }

    private static int Code(JsonElement node, int? i) => Optional(node, "weather_code", i, 99) ?? -1;
    private static IEnumerable<int> Rows(JsonElement node, int max)
    {
        int count = node.GetProperty("time").GetArrayLength();
        if (count < 1 || count > max) throw new InvalidDataException("Invalid forecast row count.");
        return Enumerable.Range(0, count);
    }
    private static DateTimeOffset Epoch(JsonElement node, int i) => DateTimeOffset.FromUnixTimeSeconds(node.GetProperty("time")[i].GetInt64());
}
