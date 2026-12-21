using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/energy"), Authorize]
public sealed class EnergyController(WattWiseDbContext db, CampusEnergy energy, CampusDemo demo) : ControllerBase
{
    [HttpGet("readings")]
    public async Task<IActionResult> Readings(Guid campusId, Guid? buildingId, Guid? floorId, Guid? roomId, DateOnly date, string source, CancellationToken ct)
    {
        if (!CampusEnergy.Valid(date, date, source)) return BadRequest(new { error = "Select a valid date and reading source." });
        var campus = await db.Set<Campus>().FindAsync([campusId], ct);
        if (campus is null) return NotFound();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(campus.TimeZone);
        var start = RoomSchedule.Midnight(date, zone);
        var end = RoomSchedule.Midnight(date.AddDays(1), zone);
        var keys = RoomContext.Query(db).Where(x => x.Campus.Id == campusId && (buildingId == null || x.Building.Id == buildingId)
            && (floorId == null || x.Floor.Id == floorId) && (roomId == null || x.Room.Id == roomId)).Select(x => x.Room.Id);
        return Ok(await db.Set<EnergyReading>().AsNoTracking().Where(x => keys.Contains(x.RoomId) &&
            x.Source == source && x.Hour >= start && x.Hour < end).OrderBy(x => x.Hour).ToArrayAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> Summary(Guid campusId, DateOnly from, DateOnly to, Guid? buildingId, Guid? floorId,
        Guid? roomId, string source, CancellationToken ct)
    {
        if (!CampusEnergy.Valid(from, to, source)) return BadRequest(new { error = "Select a valid reading source and a date range of up to 366 days." });
        var result = await energy.Read(campusId, from, to, buildingId, floorId, roomId, source, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("demo"), Authorize(Roles = "administrator")]
    public async Task<IActionResult> LoadDemo(CancellationToken ct) => Ok(new { campusId = await demo.Create(ct) });

    [HttpPost("readings"), Authorize(Roles = "administrator,facility_manager")]
    public async Task<IActionResult> SaveReading(EnergyReading reading, CancellationToken ct)
    {
        var context = await RoomContext.Find(db, reading.RoomId, ct);
        if (context is null) return NotFound();
        if (reading.Source is not ("measured" or "estimated") || reading.Hour == default)
            return BadRequest(new { error = "Enter a measured or estimated reading with a timestamp." });
        var hour = reading.Hour.ToUniversalTime();
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(hour, context.Zone).DateTime);
        if (!CampusEnergy.Valid(date, date, "measured")) return BadRequest(new { error = "Timestamp is outside the supported campus date range." });
        if ((hour - RoomSchedule.Midnight(date, context.Zone)).Ticks % TimeSpan.TicksPerHour != 0)
            return BadRequest(new { error = "Use a campus-local hourly timestamp." });
        reading.Hour = hour;
        await WattWise.Infrastructure.RoomReadings.Upsert(db, reading, ct);
        return NoContent();
    }

    [HttpPost("estimate"), Authorize(Roles = "administrator,facility_manager")]
    public async Task<IActionResult> Estimate(RoomEnergyEstimate request, CancellationToken ct)
    {
        if (!CampusEnergy.Valid(request.Date, request.Date, "estimated"))
            return BadRequest(new { error = "Select a valid estimation date." });
        var context = await RoomContext.Find(db, request.RoomId, ct);
        if (context is null) return NotFound();
        var occupancy = await context.Occupancy(db, request.Date, ct);
        var inventory = await db.Set<Equipment>().Where(x => x.RoomId == request.RoomId).ToArrayAsync(ct);
        if (inventory.Length == 0) return UnprocessableEntity(new { error = "Add room equipment before calculating an estimate." });
        double Rating(string kind) => inventory.Where(x => x.Category == kind).Sum(x => x.Quantity * x.RatedKw);
        var hvac = Rating("hvac");
        var lighting = Rating("lighting");
        var computers = Rating("computer");
        var other = Rating("other");
        var readings = occupancy.Select(hour =>
        {
            var occupied = hour.Effective > 0;
            return new EnergyReading { RoomId = request.RoomId, Hour = hour.Hour, Source = "estimated",
                HvacKwh = occupied ? hvac * 0.65 : 0, LightingKwh = occupied ? lighting : 0,
                EquipmentKwh = occupied ? computers * 0.8 + other * 0.65 : computers * 0.03 + other * 0.05 };
        }).ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var reading in readings) await RoomReadings.Upsert(db, reading, ct);
        await transaction.CommitAsync(ct);
        return Ok(new { hours = readings.Length, source = "estimated",
            methodology = "Rated hourly loads using occupied and standby equipment duty factors." });
    }
}

public sealed record RoomEnergyEstimate(Guid RoomId, DateOnly Date);
