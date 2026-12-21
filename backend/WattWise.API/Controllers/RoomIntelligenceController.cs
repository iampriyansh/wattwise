using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/intelligence"), Authorize]
public sealed class RoomIntelligenceController(WattWiseDbContext db, IHttpClientFactory clients, CampusWeather weather) : ControllerBase
{
    private const string Managers = "administrator,facility_manager";

    [HttpGet("weather/{campusId:guid}")]
    public async Task<IActionResult> Forecast(Guid campusId, DateOnly date, CancellationToken ct)
    {
        if (!CampusEnergy.Valid(date, date, "estimated")) return BadRequest(new { error = "Select a valid campus date." });
        var campus = await db.Set<Campus>().FindAsync([campusId], ct);
        if (campus is null) return NotFound();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(campus.TimeZone);
        return Ok(await weather.Get(campus, RoomSchedule.Estimate(date, zone, [], []).Select(x => x.Hour).ToArray(), zone, ct));
    }

    [HttpGet("recommendations")]
    public async Task<IActionResult> Recommendations(Guid? roomId, CancellationToken ct) => Ok(await db.Set<Recommendation>()
        .Where(x => roomId == null || x.RoomId == roomId).OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync(ct));

    [HttpPost("recommendations"), Authorize(Roles = Managers)]
    public async Task<IActionResult> Optimize(OptimizeRoom request, CancellationToken ct)
    {
        if (!CampusEnergy.Valid(request.Date, request.Date, "simulated"))
            return BadRequest(new { error = "Select a valid scenario date." });
        var context = await RoomContext.Find(db, request.RoomId, ct);
        if (context is null) return NotFound();
        var room = context.Room;
        var occupancy = await context.Occupancy(db, request.Date, ct);
        if (occupancy.Length == 0) return UnprocessableEntity(new { error = "The selected campus date has no hourly intervals." });
        var weatherRows = await weather.Get(context.Campus, occupancy.Select(x => x.Hour).ToArray(), context.Zone, ct);
        var equipment = await db.Set<Equipment>().Where(x => x.RoomId == request.RoomId).ToListAsync(ct);
        double Rating(string category) => equipment.Where(x => x.Category == category).Sum(x => x.Quantity * x.RatedKw);
        var start = occupancy[0].Hour;
        var observed = await db.Set<EnergyReading>().Where(x => x.RoomId == room.Id && x.Source == "measured" &&
            x.Hour < start && x.Hour >= start.AddHours(-2) && x.IndoorC != null).OrderByDescending(x => x.Hour)
            .Select(x => x.IndoorC).FirstOrDefaultAsync(ct);
        var result = await Ml("/v1/rooms/optimize", new
        {
            hours = occupancy.Zip(weatherRows, (row, forecast) => new
            {
                hour = row.Hour,
                local_hour = TimeZoneInfo.ConvertTime(row.Hour, context.Zone).Hour,
                outdoor_c = forecast.OutdoorC,
                humidity = forecast.Humidity,
                occupants = row.Source == "scheduled" ? row.ScheduledPeak : row.Effective,
                occupancy_source = row.Source
            }),
            area_m2 = room.AreaM2, min_comfort_c = room.MinComfortC, max_comfort_c = room.MaxComfortC,
            initial_c = request.InitialC ?? observed ?? (room.MinComfortC + room.MaxComfortC) / 2,
            open_hour = room.OpenHour, close_hour = room.CloseHour, hvac_kw = Rating("hvac"),
            lighting_kw = Rating("lighting"), computer_kw = Rating("computer"), other_kw = Rating("other")
        }, ct);
        var baseline = result.GetProperty("baseline").GetProperty("energyKwh").GetDouble();
        var optimized = result.GetProperty("optimized");
        var energy = optimized.GetProperty("energyKwh").GetDouble();
        var recommendation = new Recommendation
        {
            RoomId = room.Id, Date = request.Date,
            WeatherSource = string.Join(", ", weatherRows.Select(x => x.Source).Distinct()),
            BaselineKwh = baseline, OptimizedKwh = energy,
            CostSavings = (baseline - energy) * context.Building.TariffPerKwh,
            CarbonSavingsKg = (baseline - energy) * context.Building.CarbonKgPerKwh, Currency = context.Campus.Currency,
            ComfortableHours = optimized.GetProperty("comfortableHours").GetInt32(),
            OccupiedHours = optimized.GetProperty("occupiedHours").GetInt32(), ResultJson = result.GetRawText()
        };
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var hour in optimized.GetProperty("hours").EnumerateArray())
        {
            await RoomReadings.Upsert(db, new EnergyReading { RoomId = room.Id, Source = "simulated",
                Hour = hour.GetProperty("hour").GetDateTimeOffset().ToUniversalTime(), HvacKwh = hour.GetProperty("hvacKwh").GetDouble(),
                LightingKwh = hour.GetProperty("lightingKwh").GetDouble(), EquipmentKwh = hour.GetProperty("equipmentKwh").GetDouble(),
                IndoorC = hour.GetProperty("indoorC").GetDouble() }, ct);
        }
        db.Add(recommendation);
        db.Add(new Notification { RoomId = room.Id, Kind = "optimization", Title = $"Schedule ready for {room.Name}",
            Detail = $"Review the {request.Date:yyyy-MM-dd} simulated schedule and occupied comfort before implementation." });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(recommendation);
    }

    [HttpPatch("recommendations/{id:guid}"), Authorize(Roles = Managers)]
    public async Task<IActionResult> Review(Guid id, ReviewRecommendation request, CancellationToken ct)
    {
        var item = await db.Set<Recommendation>().FindAsync([id], ct);
        if (item is null) return NotFound();
        if (item.Status != "pending") return Conflict(new { error = "This recommendation has already been reviewed." });
        item.Status = request.Status;
        item.ReviewedBy = User.FindFirstValue(ClaimTypes.NameIdentifier);
        item.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(item);
    }

    [HttpGet("anomalies")]
    public async Task<IActionResult> Alerts(Guid? roomId, string? severity, CancellationToken ct) => Ok(await db.Set<AnomalyAlert>()
        .Where(x => (roomId == null || x.RoomId == roomId) && (severity == null || x.Severity == severity))
        .OrderByDescending(x => x.Hour).Take(500).ToListAsync(ct));

    [HttpGet("anomaly-evaluation")]
    public async Task<IActionResult> Evaluate(CancellationToken ct) => Ok(await Ml("/v1/rooms/anomaly-evaluation", null, ct));

    [HttpGet("anomaly-evaluation/{format}")]
    public async Task<IActionResult> ExportEvaluation(string format, CancellationToken ct)
    {
        if (format is not ("csv" or "pdf")) return BadRequest();
        var evaluation = await Ml("/v1/rooms/anomaly-evaluation", null, ct);
        return ReportFiles.Create("wattwise-anomaly-evaluation", format, ["Metric", "Value"],
            evaluation.EnumerateObject().Select(metric => new[] { metric.Name, metric.Value.ToString() }).ToArray());
    }

    [HttpPost("anomalies/{roomId:guid}"), Authorize(Roles = Managers)]
    public async Task<IActionResult> Detect(Guid roomId, string source, CancellationToken ct)
    {
        if (source is not ("measured" or "estimated" or "simulated" or "synthetic")) return BadRequest(new { error = "Select a reading source." });
        var context = await RoomContext.Find(db, roomId, ct);
        if (context is null) return NotFound();
        var rows = await db.Set<EnergyReading>().Where(x => x.RoomId == roomId && x.Source == source)
            .OrderByDescending(x => x.Hour).Take(2160).ToListAsync(ct);
        if (rows.Count == 0) return Ok(new { newAlerts = 0, screenedHours = 0, referenceHours = 0 });
        rows.Reverse();
        var firstHour = rows[0].Hour;
        var lastHour = rows[^1].Hour;
        var slots = await db.Set<TimetableSlot>().Where(x => x.RoomId == roomId).ToListAsync(ct);
        var observed = await db.Set<OccupancyRecord>().Where(x => x.RoomId == roomId &&
            x.Hour >= firstHour && x.Hour <= lastHour).ToListAsync(ct);
        var occupancy = new Dictionary<DateTimeOffset, RoomHour>();
        foreach (var date in rows.Select(x => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(x.Hour, context.Zone).DateTime)).Distinct())
            foreach (var hour in RoomSchedule.Estimate(date, context.Zone, slots, observed.Where(x =>
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(x.Hour, context.Zone).DateTime) == date).ToArray()))
                occupancy[hour.Hour] = hour;
        var result = await Ml("/v1/rooms/anomalies", new
        {
            min_comfort_c = context.Room.MinComfortC, max_comfort_c = context.Room.MaxComfortC,
            open_hour = context.Room.OpenHour, close_hour = context.Room.CloseHour,
            rows = rows.Select(x => new { hour = x.Hour, local_hour = TimeZoneInfo.ConvertTime(x.Hour, context.Zone).Hour,
                x.Source, occupants = occupancy.GetValueOrDefault(x.Hour)?.Effective ?? 0,
                occupancy_source = occupancy.GetValueOrDefault(x.Hour)?.Source ?? "unavailable", hvac = x.HvacKwh, lighting = x.LightingKwh,
                equipment = x.EquipmentKwh, indoor_c = x.IndoorC })
        }, ct);
        var added = 0;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var alert in result.GetProperty("alerts").EnumerateArray())
        {
            var hour = alert.GetProperty("hour").GetDateTimeOffset().ToUniversalTime();
            var kind = alert.GetProperty("kind").GetString()!;
            var severity = alert.GetProperty("severity").GetString()!;
            var evidence = alert.GetProperty("evidence").GetString()!;
            var action = alert.GetProperty("action").GetString()!;
            var count = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "AnomalyAlerts" ("Id","RoomId","Hour","Source","Kind","Severity","Evidence","Action")
                VALUES ({Guid.NewGuid()},{roomId},{hour},{source},{kind},{severity},{evidence},{action})
                ON CONFLICT ("RoomId","Hour","Source","Kind") DO NOTHING
                """, ct);
            if (count == 0) continue;
            added += count;
            db.Add(new Notification { RoomId = roomId, Kind = kind, Title = $"{context.Room.Name}: {kind}",
                Detail = $"{source} · {evidence} {action}" });
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new { newAlerts = added, screenedHours = result.GetProperty("screenedHours"), referenceHours = result.GetProperty("referenceHours") });
    }

    private async Task<JsonElement> Ml(string path, object? body, CancellationToken ct)
    {
        var client = clients.CreateClient("room-ml");
        using var response = body is null ? await client.GetAsync(path, ct) : await client.PostAsJsonAsync(path, body, ct);
        if (!response.IsSuccessStatusCode)
            throw new MlServiceException((int)response.StatusCode, "Room intelligence could not process the inputs.");
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return document.RootElement.Clone();
    }
}

public sealed record OptimizeRoom(Guid RoomId, DateOnly Date, [Range(-40d, 85d)] double? InitialC);
public sealed record ReviewRecommendation([Required, RegularExpression("approved|rejected")] string Status);
