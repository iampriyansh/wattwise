using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/timetable"), Authorize]
public sealed class TimetableController(WattWiseDbContext db) : ControllerBase
{
    private const string Managers = "administrator,facility_manager";
    private const string Header = "roomId,weekday,date,kind,subject,faculty,startMinute,endMinute,occupants";

    [HttpGet]
    public Task<List<TimetableSlot>> List(Guid? roomId, CancellationToken ct) => db.Set<TimetableSlot>()
        .Where(x => roomId == null || x.RoomId == roomId).OrderBy(x => x.Date).ThenBy(x => x.Weekday)
        .ThenBy(x => x.StartMinute).ToListAsync(ct);

    [HttpPost, HttpPut("{id:guid}"), Authorize(Roles = Managers)]
    public Task<IActionResult> Save(Guid? id, TimetableSlot item, CancellationToken ct) => SaveSlots([item], id, ct);

    [HttpDelete("{id:guid}"), Authorize(Roles = Managers)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var item = await db.Set<TimetableSlot>().FindAsync([id], ct);
        if (item is null) return NotFound();
        db.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("template")]
    public FileContentResult Template() => File(Encoding.UTF8.GetBytes(Header + "\r\n"), "text/csv", "timetable-template.csv");

    [HttpPost("import"), Authorize(Roles = Managers), RequestSizeLimit(512_000)]
    public async Task<IActionResult> Import(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0) return BadRequest(new { error = "Select a CSV file." });
        using var parser = new TextFieldParser(file.OpenReadStream(), Encoding.UTF8);
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        var slots = new List<TimetableSlot>();
        try
        {
            if (parser.ReadFields() is not { } columns || !columns.SequenceEqual(Header.Split(','), StringComparer.OrdinalIgnoreCase))
                return BadRequest(new { error = "Use the timetable CSV template headers." });
            while (!parser.EndOfData)
            {
                ct.ThrowIfCancellationRequested();
                var row = parser.ReadFields();
                if (slots.Count == 2000) return BadRequest(new { error = "Import up to 2,000 entries at a time." });
                if (row is not { Length: 9 } || !Guid.TryParse(row[0], out var roomId) ||
                    !int.TryParse(row[1], out var weekday) || !int.TryParse(row[6], out var start) ||
                    !int.TryParse(row[7], out var end) || !int.TryParse(row[8], out var count))
                    return BadRequest(new { error = $"Invalid timetable record {slots.Count + 1}." });
                DateOnly? date = null;
                if (!string.IsNullOrWhiteSpace(row[2]))
                {
                    if (!DateOnly.TryParseExact(row[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                        return BadRequest(new { error = $"Use YYYY-MM-DD for the date in record {slots.Count + 1}." });
                    date = parsed;
                }
                slots.Add(new TimetableSlot { RoomId = roomId, Weekday = weekday, Date = date, Kind = row[3],
                    Subject = row[4], Faculty = row[5], StartMinute = start, EndMinute = end, Occupants = count });
            }
        }
        catch (MalformedLineException)
        {
            return BadRequest(new { error = $"Malformed CSV at line {parser.ErrorLineNumber}." });
        }
        if (slots.Count == 0) return BadRequest(new { error = "CSV contains no timetable entries." });
        return await SaveSlots(slots, null, ct);
    }

    [HttpGet("occupancy/{roomId:guid}")]
    public async Task<IActionResult> Occupancy(Guid roomId, DateOnly date, CancellationToken ct)
    {
        if (!CampusEnergy.Valid(date, date, "estimated")) return BadRequest(new { error = "Select a valid campus date." });
        var context = await RoomContext.Find(db, roomId, ct);
        if (context is null) return NotFound();
        return Ok(await context.Occupancy(db, date, ct));
    }

    [HttpPost("occupancy"), Authorize(Roles = Managers)]
    public async Task<IActionResult> RecordOccupancy(OccupancyRecord record, CancellationToken ct)
    {
        var context = await RoomContext.Find(db, record.RoomId, ct);
        if (context is null) return NotFound();
        if (record.Count > context.Room.Capacity || record.Source == "synthetic" ||
            record.Hour == default || record.Hour.UtcTicks % TimeSpan.TicksPerMinute != 0)
            return BadRequest(new { error = "Provide a minute-aligned timestamp, measured or override source, and a count within room capacity." });
        record.Hour = record.Hour.ToUniversalTime();
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(record.Hour, context.Zone).DateTime);
        var start = RoomSchedule.Midnight(date, context.Zone);
        if (!CampusEnergy.Valid(date, date, "estimated")) return BadRequest(new { error = "Timestamp is outside the supported campus date range." });
        if ((record.Hour - start).Ticks % TimeSpan.TicksPerHour != 0)
            return BadRequest(new { error = "Use the start of a campus occupancy hour." });
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "OccupancyRecords" ("Id","RoomId","Hour","Source","Count")
            VALUES ({Guid.NewGuid()}, {record.RoomId}, {record.Hour}, {record.Source}, {record.Count})
            ON CONFLICT ("RoomId","Hour","Source") DO UPDATE SET "Count" = EXCLUDED."Count"
            """, ct);
        return Ok(record);
    }

    [HttpDelete("occupancy/{roomId:guid}"), Authorize(Roles = Managers)]
    public async Task<IActionResult> ClearOverride(Guid roomId, DateTimeOffset hour, CancellationToken ct)
    {
        var utc = hour.ToUniversalTime();
        await db.Set<OccupancyRecord>().Where(x => x.RoomId == roomId && x.Hour == utc && x.Source == "override").ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private async Task<IActionResult> SaveSlots(IReadOnlyList<TimetableSlot> items, Guid? id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(901372)", ct);
        var existing = id.HasValue ? await db.Set<TimetableSlot>().FindAsync([id.Value], ct) : null;
        if (id.HasValue && existing is null) return NotFound();
        var roomIds = items.Select(x => x.RoomId).Distinct().ToArray();
        var rooms = await db.Set<Room>().Where(x => roomIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var scheduled = await db.Set<TimetableSlot>().Where(x => roomIds.Contains(x.RoomId) && x.Id != id).ToListAsync(ct);
        foreach (var item in items)
        {
            var validation = new List<ValidationResult>();
            if (!Validator.TryValidateObject(item, new ValidationContext(item), validation, true))
                return BadRequest(new { error = validation[0].ErrorMessage });
            if (!rooms.TryGetValue(item.RoomId, out var room) || item.Occupants > room.Capacity ||
                item.StartMinute >= item.EndMinute || (item.Kind != "class" && item.Date is null) ||
                (item.Kind == "holiday" && (item.StartMinute != 0 || item.EndMinute != 1440 || item.Occupants != 0)))
                return BadRequest(new { error = $"Invalid room, time range, or occupancy for '{item.Subject}'. Events need a date and holidays cover the whole day." });
            var conflict = scheduled.FirstOrDefault(x => RoomSchedule.Conflicts(x, item));
            if (conflict is not null)
                return Conflict(new { error = $"'{item.Subject}' overlaps '{conflict.Subject}' in the same room." });
            item.Id = id ?? Guid.NewGuid();
            scheduled.Add(item);
            if (existing is null) db.Add(item);
            else db.Entry(existing).CurrentValues.SetValues(item);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(items);
    }
}
