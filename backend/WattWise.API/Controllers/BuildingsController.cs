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

    [HttpPost, HttpPut("{id:guid}"), Authorize(Roles = "administrator,facility_manager")]
    public async Task<ActionResult<Building>> Save(Guid? id, CreateBuildingRequest request, CancellationToken ct)
    {
        var building = id.HasValue ? await db.Buildings.FindAsync([id.Value], ct) : new Building();
        if (building is null) return NotFound();
        var code = request.Code.Trim();
        var campus = request.CampusId.HasValue
            ? await db.Set<Campus>().FindAsync([request.CampusId.Value], ct)
            : await db.Set<Campus>().SingleOrDefaultAsync(x => x.Name == request.Campus.Trim(), ct);
        if (campus is null && request.CampusId is not null) return BadRequest(new { error = "Campus does not exist." });
        if (campus is null)
        {
            if (!User.IsInRole("administrator")) return BadRequest(new { error = "Select an existing campus." });
            campus = new Campus { Name = request.Campus.Trim() };
            db.Add(campus);
        }
        if (await db.Buildings.AnyAsync(x => x.Code == code && x.Campus == campus.Name && x.Id != building.Id, ct))
            return Conflict(new { error = "Building code already exists in this campus." });
        building.Code = code;
        building.Name = request.Name.Trim();
        building.Campus = campus.Name;
        building.CampusId = campus.Id;
        building.FloorAreaM2 = request.FloorAreaM2;
        building.OccupancyCapacity = request.OccupancyCapacity;
        building.OpenHour = request.OpenHour;
        building.CloseHour = request.CloseHour;
        building.HvacCapacityKwh = request.HvacCapacityKwh;
        building.TariffPerKwh = request.TariffPerKwh;
        building.CarbonKgPerKwh = request.CarbonKgPerKwh;
        if (id is null) db.Buildings.Add(building);
        await db.SaveChangesAsync(ct);
        return id is null ? Created($"/api/buildings/{building.Id}", building) : Ok(building);
    }

    [HttpDelete("{id:guid}"), Authorize(Roles = "administrator,facility_manager")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var building = await db.Buildings.FindAsync([id], ct);
        if (building is null) return NotFound();
        db.Buildings.Remove(building);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
