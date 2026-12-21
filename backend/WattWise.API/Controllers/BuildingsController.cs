using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/buildings"), Authorize]
public sealed class BuildingsController(WattWiseDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<Building>> List(CancellationToken ct) =>
        await db.Buildings.OrderBy(x => x.Name).ToListAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Building>> Get(Guid id, CancellationToken ct)
    {
        var building = await db.Buildings.FindAsync([id], ct);
        return building is null ? NotFound() : Ok(building);
    }

    [HttpPost, Authorize(Roles = "administrator,facility_manager")]
    public async Task<ActionResult<Building>> Create(CreateBuildingRequest request, CancellationToken ct)
    {
        var code = request.Code.Trim();
        var campus = request.Campus.Trim();
        if (await db.Buildings.AnyAsync(x => x.Code == code && x.Campus == campus, ct))
            return Conflict(new { error = "Building code already exists in this campus." });
        var building = new Building { Code = code, Name = request.Name.Trim(), Campus = campus,
            FloorAreaM2 = request.FloorAreaM2, OccupancyCapacity = request.OccupancyCapacity,
            OpenHour = request.OpenHour, CloseHour = request.CloseHour,
            HvacCapacityKwh = request.HvacCapacityKwh, TariffPerKwh = request.TariffPerKwh,
            CarbonKgPerKwh = request.CarbonKgPerKwh };
        db.Buildings.Add(building);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { error = "Building code already exists in this campus." }); }
        return Created($"/api/buildings/{building.Id}", building);
    }
}
