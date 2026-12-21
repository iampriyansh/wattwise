using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/assets"), Authorize]
public sealed class AssetsController(WattWiseDbContext db) : ControllerBase
{
    [HttpGet("campuses")]
    public Task<List<Campus>> Campuses(CancellationToken ct) => db.Set<Campus>().OrderBy(x => x.Name).ToListAsync(ct);

    [HttpGet("floors")]
    public Task<List<Floor>> Floors(Guid? buildingId, CancellationToken ct) => db.Set<Floor>()
        .Where(x => buildingId == null || x.BuildingId == buildingId).OrderBy(x => x.Level).ToListAsync(ct);

    [HttpGet("rooms")]
    public Task<List<Room>> Rooms(Guid? floorId, CancellationToken ct) => db.Set<Room>()
        .Where(x => floorId == null || x.FloorId == floorId).OrderBy(x => x.Number).ToListAsync(ct);

    [HttpGet("equipment")]
    public Task<List<Equipment>> Equipment(Guid? roomId, CancellationToken ct) => db.Set<Equipment>()
        .Where(x => roomId == null || x.RoomId == roomId).OrderBy(x => x.Name).ToListAsync(ct);

    [HttpPost("campuses"), HttpPut("campuses/{id:guid}"), Authorize(Roles = "administrator")]
    public async Task<IActionResult> SaveCampus(Guid? id, Campus item, CancellationToken ct)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(item.TimeZone, out _))
            return BadRequest(new { error = "Use a valid campus time zone, such as Asia/Kolkata." });
        item.Name = item.Name.Trim();
        if (id is Guid campusId)
        {
            var existing = await db.Set<Campus>().FindAsync([campusId], ct);
            if (existing is null) return NotFound();
            item.Synthetic = existing.Synthetic;
            if (existing.Latitude != item.Latitude || existing.Longitude != item.Longitude || existing.WeatherEnabled != item.WeatherEnabled)
                db.RemoveRange(await db.Set<WeatherReading>().Where(x => x.CampusId == id).ToListAsync(ct));
            var buildings = await db.Buildings.Where(x => x.CampusId == id).ToListAsync(ct);
            foreach (var building in buildings) building.Campus = item.Name;
        }
        else item.Synthetic = false;
        return await Save(id, item, ct);
    }

    [HttpPost("floors"), HttpPut("floors/{id:guid}"), Authorize(Roles = "administrator,facility_manager")]
    public Task<IActionResult> SaveFloor(Guid? id, Floor item, CancellationToken ct) => Save(id, item, ct);

    [HttpPost("rooms"), HttpPut("rooms/{id:guid}"), Authorize(Roles = "administrator,facility_manager")]
    public async Task<IActionResult> SaveRoom(Guid? id, Room item, CancellationToken ct)
    {
        if (item.OpenHour >= item.CloseHour || item.MinComfortC >= item.MaxComfortC)
            return BadRequest(new { error = "Closing hour and maximum comfort temperature must exceed their lower limits." });
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(901372)", ct);
        if (id.HasValue && await db.Set<TimetableSlot>().AnyAsync(x => x.RoomId == id && x.Occupants > item.Capacity, ct))
            return Conflict(new { error = "Existing timetable entries exceed the proposed room capacity." });
        var result = await Save(id, item, ct);
        if (result is OkObjectResult) await transaction.CommitAsync(ct);
        return result;
    }

    [HttpPost("equipment"), HttpPut("equipment/{id:guid}"), Authorize(Roles = "administrator,facility_manager")]
    public Task<IActionResult> SaveEquipment(Guid? id, Equipment item, CancellationToken ct) => Save(id, item, ct);

    [HttpDelete("campuses/{id:guid}"), Authorize(Roles = "administrator")]
    public Task<IActionResult> DeleteCampus(Guid id, CancellationToken ct) => Delete<Campus>(id, ct);

    [HttpDelete("{kind}/{id:guid}"), Authorize(Roles = "administrator,facility_manager")]
    public Task<IActionResult> DeleteAsset(string kind, Guid id, CancellationToken ct) => kind switch
    {
        "floors" => Delete<Floor>(id, ct),
        "rooms" => Delete<Room>(id, ct),
        "equipment" => Delete<Equipment>(id, ct),
        _ => Task.FromResult<IActionResult>(NotFound())
    };

    private async Task<IActionResult> Save<T>(Guid? id, T item, CancellationToken ct) where T : class, CampusRecord
    {
        item.Id = id ?? Guid.NewGuid();
        if (id is null) db.Add(item);
        else
        {
            var existing = await db.Set<T>().FindAsync([id.Value], ct);
            if (existing is null) return NotFound();
            db.Entry(existing).CurrentValues.SetValues(item);
        }
        await db.SaveChangesAsync(ct);
        return Ok(item);
    }

    private async Task<IActionResult> Delete<T>(Guid id, CancellationToken ct) where T : class, CampusRecord
    {
        var item = await db.Set<T>().FindAsync([id], ct);
        if (item is null) return NotFound();
        db.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
