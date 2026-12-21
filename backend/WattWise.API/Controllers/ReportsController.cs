using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/reports"), Authorize]
public sealed class ReportsController(WattWiseDbContext db, CampusEnergy energy) : ControllerBase
{
    [HttpGet("energy/{kind}/{format}")]
    public async Task<IActionResult> Energy(string kind, string format, Guid campusId, DateOnly from, DateOnly to,
        Guid? buildingId, Guid? floorId, Guid? roomId, string source, CancellationToken ct)
    {
        if (format is not ("csv" or "pdf") || kind is not ("campus" or "buildings" or "floors" or "rooms" or "carbon" or "savings") ||
            !CampusEnergy.Valid(from, to, source)) return BadRequest(new { error = "Check the report type, reading source, and date range." });
        var summary = await energy.Read(campusId, from, to, buildingId, floorId, roomId, source, ct);
        if (summary is null) return NotFound();
        if (kind == "savings")
        {
            var selectedRooms = await RoomContext.Query(db).Where(x => x.Campus.Id == campusId &&
                (buildingId == null || x.Building.Id == buildingId) && (floorId == null || x.Floor.Id == floorId) &&
                (roomId == null || x.Room.Id == roomId)).Select(x => x.Room.Id).ToArrayAsync(ct);
            var recommendations = await db.Set<Recommendation>().AsNoTracking().Where(x => selectedRooms.Contains(x.RoomId) &&
                x.Date >= from && x.Date <= to && x.Status != "rejected").OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
            var monthly = recommendations.DistinctBy(x => (x.RoomId, x.Date)).GroupBy(x => x.Date.ToString("yyyy-MM")).OrderBy(x => x.Key);
            return ReportFiles.Create("wattwise-monthly-savings", format,
                ["Month", "Source", "kWh savings", "Cost savings", "Currency", "Carbon savings (kg)"],
                monthly.Select(x => new[] { x.Key, "simulated", ReportFiles.Number(x.Sum(y => y.BaselineKwh - y.OptimizedKwh)),
                    ReportFiles.Number(x.Sum(y => y.CostSavings)), summary.Currency, ReportFiles.Number(x.Sum(y => y.CarbonSavingsKg)) }).ToArray());
        }
        var groups = kind switch
        {
            "buildings" => summary.Buildings,
            "floors" => summary.Floors,
            "rooms" => summary.Rooms,
            "carbon" => summary.Monthly,
            _ => summary.Daily
        };
        return ReportFiles.Create($"wattwise-{kind}-energy", format,
            ["Period or location", "Source", "HVAC kWh", "Lighting kWh", "Equipment kWh", "Total kWh", "Cost", "Currency", "Carbon kg", "Readings"],
            groups.Select(x => new[] { x.Name, source, ReportFiles.Number(x.Energy.HvacKwh),
                ReportFiles.Number(x.Energy.LightingKwh), ReportFiles.Number(x.Energy.EquipmentKwh), ReportFiles.Number(x.Energy.Kwh),
                ReportFiles.Number(x.Energy.Cost), summary.Currency, ReportFiles.Number(x.Energy.CarbonKg), x.Energy.ReadingCount.ToString() }).ToArray());
    }

    [HttpGet("recommendations/{id:guid}/{format}")]
    public async Task<IActionResult> Schedule(Guid id, string format, CancellationToken ct)
    {
        if (format is not ("csv" or "pdf")) return BadRequest();
        var recommendation = await db.Set<Recommendation>().FindAsync([id], ct);
        if (recommendation is null) return NotFound();
        using var result = JsonDocument.Parse(recommendation.ResultJson);
        return ReportFiles.Create("wattwise-hvac-schedule", format,
            ["Hour UTC", "Source", "Status", "Occupants", "Setpoint C", "HVAC kWh", "Lighting on", "Indoor C", "Comfort deviation C"],
            result.RootElement.GetProperty("optimized").GetProperty("hours").EnumerateArray().Select(x => new[]
            {
                x.GetProperty("hour").GetString() ?? "", "simulated", recommendation.Status, x.GetProperty("occupants").ToString(),
                x.GetProperty("setpointC").ToString(), x.GetProperty("hvacKwh").ToString(), x.GetProperty("lightingRecommended").ToString(),
                x.GetProperty("indoorC").ToString(), x.GetProperty("comfortViolationC").ToString()
            }).ToArray());
    }

    [HttpGet("anomalies/{format}")]
    public async Task<IActionResult> Anomalies(string format, Guid campusId, DateOnly from, DateOnly to, string source,
        Guid? buildingId, Guid? roomId, CancellationToken ct)
    {
        if (format is not ("csv" or "pdf") || !CampusEnergy.Valid(from, to, source)) return BadRequest();
        var campus = await db.Set<Campus>().FindAsync([campusId], ct);
        if (campus is null) return NotFound();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(campus.TimeZone);
        var start = WattWise.Application.RoomSchedule.Midnight(from, zone);
        var end = WattWise.Application.RoomSchedule.Midnight(to.AddDays(1), zone);
        var rows = await (from location in RoomContext.Query(db)
            join alert in db.Set<AnomalyAlert>().AsNoTracking() on location.Room.Id equals alert.RoomId
            where location.Campus.Id == campusId && (buildingId == null || location.Building.Id == buildingId) &&
                (roomId == null || location.Room.Id == roomId) && alert.Source == source && alert.Hour >= start && alert.Hour < end
            orderby alert.Hour descending
            select new { alert, location.Room.Name }).ToListAsync(ct);
        return ReportFiles.Create("wattwise-anomalies", format, ["Hour UTC", "Room", "Source", "Severity", "Event", "Evidence", "Recommended action"],
            rows.Select(x => new[] { x.alert.Hour.ToString("O"), x.Name, x.alert.Source, x.alert.Severity, x.alert.Kind,
                x.alert.Evidence, x.alert.Action }).ToArray());
    }

    [HttpGet("model/{format}"), Authorize(Roles = "administrator")]
    public async Task<IActionResult> Model(string format, CancellationToken ct, string kind = "thermal")
    {
        if (format is not ("csv" or "pdf" or "json") || kind is not ("thermal" or "ashrae")) return BadRequest();
        var artifact = kind == "ashrae"
            ? await db.Set<ForecastEvaluation>().AsNoTracking().OrderByDescending(x => x.CreatedAt)
                .Select(x => new Evaluation(x.MetricsJson, x.DatasetSource, x.CreatedAt)).FirstOrDefaultAsync(ct)
            : await db.ModelArtifacts.AsNoTracking().Where(x => x.Name == "thermal-twin")
                .Select(x => new Evaluation(x.EvaluationJson, x.DatasetSource, x.CreatedAt)).SingleOrDefaultAsync(ct);
        if (format == "json") return Ok(artifact?.EvaluationJson is string json
            ? new { artifact.DatasetSource, artifact.CreatedAt, Metrics = (JsonElement?)JsonSerializer.Deserialize<JsonElement>(json) }
            : null);
        var rows = artifact?.EvaluationJson is string evaluation
            ? JsonSerializer.Deserialize<JsonElement>(evaluation).EnumerateObject().Select(x =>
                new[] { artifact.DatasetSource, artifact.CreatedAt.ToString("O"), x.Name, x.Value.ToString() })
                .Where(x => x[2] != "recent").ToArray() : [];
        return ReportFiles.Create($"wattwise-{kind}-evaluation", format, ["Dataset", "Evaluation timestamp", "Metric", "Value"], rows);
    }

    private sealed record Evaluation(string? EvaluationJson, string DatasetSource, DateTimeOffset CreatedAt);

    [HttpGet("scenarios.csv")]
    public async Task<IActionResult> ScenarioCsv(CancellationToken ct)
    {
        var query = db.Scenarios.AsNoTracking();
        if (!User.IsInRole("administrator")) query = query.Where(x => x.CreatedByUserId == User.FindFirstValue(ClaimTypes.NameIdentifier));
        var scenarios = await query.OrderByDescending(x => x.CreatedAt).Take(10_000).ToListAsync(ct);
        static string Escape(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var lines = new List<string> { "scenario_id,building_id,name,created_at_utc,approved,inputs_json,result_json" };
        lines.AddRange(scenarios.Select(x => string.Join(",", new[] { x.Id.ToString(), x.BuildingId.ToString(), Escape(x.Name), Escape(x.CreatedAt.ToString("O")), x.IsApproved.ToString(), Escape(x.InputsJson), Escape(x.ResultJson) })));
        return File(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', lines)), "text/csv; charset=utf-8", "wattwise-scenarios.csv");
    }
}
