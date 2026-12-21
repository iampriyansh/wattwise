using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/scenarios"), Authorize]
public sealed class ScenariosController(WattWiseDbContext db, ISimulationService ml, IMlOperations mlOperations) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<SimulationScenario>> List(CancellationToken ct)
    {
        var query = db.Scenarios.AsNoTracking();
        if (!User.IsInRole("administrator")) query = query.Where(x => x.CreatedByUserId == User.FindFirstValue(ClaimTypes.NameIdentifier));
        return await query.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(ct);
    }

    [HttpPost, Authorize(Roles = "administrator,facility_manager")]
    public async Task<ActionResult<SimulationResult>> Simulate(SimulationRequest request, CancellationToken ct)
    {
        var building = await db.Buildings.SingleOrDefaultAsync(x => x.Id == request.BuildingId, ct);
        if (building is null) return NotFound(new { error = "Building not found." });
        if (building.OccupancyCapacity > 0 && request.Occupants > building.OccupancyCapacity)
            return BadRequest(new { error = "Scenario occupancy exceeds the selected building capacity." });
        request = request with { OpenHour = building.OpenHour, CloseHour = building.CloseHour,
            HvacCapacityKwh = building.HvacCapacityKwh, TariffPerKwh = building.TariffPerKwh,
            CarbonKgPerKwh = building.CarbonKgPerKwh, Name = request.Name.Trim() };
        var artifactSha = await db.ModelArtifacts.Where(x => x.Name == "thermal-twin").Select(x => x.Sha256).SingleOrDefaultAsync(ct);
        if (artifactSha is not null && !string.Equals(await mlOperations.GetThermalVersionAsync(ct), artifactSha, StringComparison.Ordinal))
        {
            var artifactBytes = await db.ModelArtifacts.Where(x => x.Name == "thermal-twin").Select(x => x.Data).SingleAsync(ct);
            await mlOperations.RestoreThermalAsync(artifactBytes, artifactSha, ct);
        }
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("User identity claim is missing.");
        var result = await ml.RunAsync(request, userId, ct);
        var rowId = Guid.NewGuid();
        result = result with { ScenarioId = rowId.ToString() };
        var row = new SimulationScenario
        {
            Id = rowId, BuildingId = request.BuildingId, Name = request.Name, CreatedByUserId = userId,
            InputsJson = JsonSerializer.Serialize(request, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            ResultJson = JsonSerializer.Serialize(result, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
        db.Scenarios.Add(row);
        await db.SaveChangesAsync(ct);
        return Ok(result);
    }

    [HttpPatch("{scenarioId:guid}/approval"), Authorize(Roles = "administrator,facility_manager")]
    public async Task<IActionResult> UpdateApproval(Guid scenarioId, [FromBody] bool isApproved, CancellationToken ct)
    {
        var scenario = await db.Scenarios.SingleOrDefaultAsync(x => x.Id == scenarioId, ct);
        if (scenario is null) return NotFound();
        if (!User.IsInRole("administrator") && scenario.CreatedByUserId != User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        scenario.IsApproved = isApproved;
        await db.SaveChangesAsync(ct);
        return Ok(new { scenario.Id, scenario.IsApproved });
    }
}
