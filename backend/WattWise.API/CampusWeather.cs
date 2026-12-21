using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API;

public sealed record WeatherHour(DateTimeOffset Hour, double OutdoorC, double Humidity, int? ConditionCode, string Source);

public sealed class CampusWeather(IHttpClientFactory clients, WattWiseDbContext db, ILogger<CampusWeather> logger)
{
    public async Task<WeatherHour[]> Get(Campus campus, DateTimeOffset[] hours, TimeZoneInfo zone, CancellationToken ct)
    {
        if (hours.Length == 0) return [];
        var first = FloorHour(hours.Min());
        var last = FloorHour(hours.Max());
        var now = DateTimeOffset.UtcNow;
        var cacheAfter = now.AddMinutes(-30);
        var cached = await db.Set<WeatherReading>().AsNoTracking()
            .Where(x => x.CampusId == campus.Id && x.Hour >= first && x.Hour <= last).ToListAsync(ct);
        var byHour = cached.ToDictionary(x => x.Hour);
        if (campus.WeatherEnabled && first >= FloorHour(now).AddHours(-24) && last < now.AddDays(7) &&
            hours.Any(hour => !byHour.TryGetValue(FloorHour(hour), out var row) || row.FetchedAt < cacheAfter))
        {
            try
            {
                var client = clients.CreateClient("weather");
                var path = FormattableString.Invariant($"/v1/forecast?latitude={campus.Latitude}&longitude={campus.Longitude}&hourly=temperature_2m,relative_humidity_2m,weather_code&timezone=GMT&past_days=1&forecast_days=7");
                using var response = await client.GetAsync(path, ct);
                response.EnsureSuccessStatusCode();
                await using var content = await response.Content.ReadAsStreamAsync(ct);
                using var document = await JsonDocument.ParseAsync(content, cancellationToken: ct);
                var values = document.RootElement.GetProperty("hourly");
                var times = values.GetProperty("time");
                var wanted = hours.Select(FloorHour).ToHashSet();
                for (var index = 0; index < times.GetArrayLength(); index++)
                {
                    var timestamp = DateTimeOffset.Parse(times[index].GetString()!, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal).ToUniversalTime();
                    if (!wanted.Contains(timestamp)) continue;
                    var outdoor = values.GetProperty("temperature_2m")[index];
                    var humidity = values.GetProperty("relative_humidity_2m")[index];
                    var condition = values.GetProperty("weather_code")[index];
                    if (outdoor.ValueKind != JsonValueKind.Number || humidity.ValueKind != JsonValueKind.Number) continue;
                    var row = new WeatherReading { CampusId = campus.Id, Hour = timestamp, OutdoorC = outdoor.GetDouble(),
                        Humidity = humidity.GetDouble(), ConditionCode = condition.ValueKind == JsonValueKind.Number ? condition.GetInt32() : null,
                        FetchedAt = now };
                    await db.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO "WeatherReadings" ("Id","CampusId","Hour","OutdoorC","Humidity","ConditionCode","FetchedAt")
                        VALUES ({row.Id},{row.CampusId},{row.Hour},{row.OutdoorC},{row.Humidity},{row.ConditionCode},{row.FetchedAt})
                        ON CONFLICT ("CampusId","Hour") DO UPDATE SET "OutdoorC" = EXCLUDED."OutdoorC",
                          "Humidity" = EXCLUDED."Humidity", "ConditionCode" = EXCLUDED."ConditionCode", "FetchedAt" = EXCLUDED."FetchedAt"
                        WHERE "WeatherReadings"."FetchedAt" <= EXCLUDED."FetchedAt"
                        """, ct);
                    byHour[timestamp] = row;
                }
            }
            catch (Exception exception) when (!ct.IsCancellationRequested &&
                exception is HttpRequestException or OperationCanceledException or JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
            {
                logger.LogWarning(exception, "Forecast retrieval failed for campus {CampusId}", campus.Id);
            }
        }
        return hours.Select(hour =>
        {
            if (campus.WeatherEnabled && byHour.TryGetValue(FloorHour(hour), out var row))
                return new WeatherHour(hour, row.OutdoorC, row.Humidity, row.ConditionCode, row.FetchedAt >= cacheAfter ? "Open-Meteo forecast" : "cached Open-Meteo forecast");
            var localHour = TimeZoneInfo.ConvertTime(hour, zone).TimeOfDay.TotalHours;
            return new WeatherHour(hour, 27 + 6 * Math.Cos((localHour - 14) * Math.PI / 12), 60, null, "synthetic fallback");
        }).ToArray();
    }

    private static DateTimeOffset FloorHour(DateTimeOffset hour) => new(hour.UtcTicks / TimeSpan.TicksPerHour * TimeSpan.TicksPerHour, TimeSpan.Zero);
}
