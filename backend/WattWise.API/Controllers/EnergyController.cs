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
        if ((hour - RoomSchedule.Midnight(date, context.Zone)).Ticks % TimeSpan.TicksPerHour != 0)
            return BadRequest(new { error = "Use a campus-local hourly timestamp." });
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "EnergyReadings" ("Id","RoomId","Hour","Source","HvacKwh","LightingKwh","EquipmentKwh","IndoorC")
            VALUES ({Guid.NewGuid()},{reading.RoomId},{hour},{reading.Source},{reading.HvacKwh},{reading.LightingKwh},{reading.EquipmentKwh},{reading.IndoorC})
            ON CONFLICT ("RoomId","Hour","Source") DO UPDATE SET "HvacKwh" = EXCLUDED."HvacKwh",
                "LightingKwh" = EXCLUDED."LightingKwh", "EquipmentKwh" = EXCLUDED."EquipmentKwh", "IndoorC" = EXCLUDED."IndoorC"
            """, ct);
        return Ok();
    }
}
