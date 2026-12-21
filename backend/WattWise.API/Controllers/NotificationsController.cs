using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/notifications"), Authorize]
public sealed class NotificationsController(WattWiseDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string? kind, bool unread = false, CancellationToken ct = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Unauthorized();
        var query =
            from notification in db.Set<Notification>().AsNoTracking()
            join receipt in db.Set<NotificationReceipt>().Where(x => x.UserId == userId)
                on notification.Id equals receipt.NotificationId into receipts
            from receipt in receipts.DefaultIfEmpty()
            where (kind == null || notification.Kind == kind) && (!unread || receipt == null || receipt.ReadAt == null)
            orderby notification.CreatedAt descending
            select new { notification.Id, notification.Kind, notification.Title, notification.Detail, notification.CreatedAt,
                notification.RoomId, ReadAt = receipt == null ? null : receipt.ReadAt,
                AcknowledgedAt = receipt == null ? null : receipt.AcknowledgedAt };
        return Ok(await query.Take(500).ToListAsync(ct));
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, NotificationState state, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Unauthorized();
        if (!await db.Set<Notification>().AnyAsync(x => x.Id == id, ct)) return NotFound();
        var now = DateTimeOffset.UtcNow;
        DateTimeOffset? read = state.Status is "read" or "acknowledged" ? now : null;
        DateTimeOffset? acknowledged = state.Status == "acknowledged" ? now : null;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "NotificationReceipts" ("Id","NotificationId","UserId","ReadAt","AcknowledgedAt")
            VALUES ({Guid.NewGuid()},{id},{userId},{read},{acknowledged})
            ON CONFLICT ("NotificationId","UserId") DO UPDATE SET "ReadAt" = EXCLUDED."ReadAt",
                "AcknowledgedAt" = COALESCE("NotificationReceipts"."AcknowledgedAt", EXCLUDED."AcknowledgedAt")
            """, ct);
        return NoContent();
    }

    [HttpGet("upcoming")]
    public async Task<IActionResult> Upcoming(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var rooms = await RoomContext.Query(db).AsNoTracking().ToListAsync(ct);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var earliest = today.AddDays(-1);
        var latest = today.AddDays(2);
        var entries = (await db.Set<TimetableSlot>().AsNoTracking().Where(x => x.Date == null ||
            (x.Date >= earliest && x.Date <= latest)).ToListAsync(ct)).ToLookup(x => x.RoomId);
        var upcoming = rooms.SelectMany(room =>
        {
            var localDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, room.Zone).DateTime);
            return Enumerable.Range(0, 3).SelectMany(offset =>
            {
                var date = localDay.AddDays(offset);
                var slots = entries[room.Room.Id].Where(x => x.Date == date ||
                    (x.Date == null && x.Weekday == (int)date.DayOfWeek)).ToArray();
                var holiday = slots.Any(x => x.Kind == "holiday");
                return slots.Where(x => x.Kind == "event" || (!holiday && x.Kind == "class")).Select(x =>
                {
                    var local = date.ToDateTime(TimeOnly.MinValue).AddMinutes(x.StartMinute);
                    var start = room.Zone.IsInvalidTime(local) ? DateTimeOffset.MinValue :
                        new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, room.Zone));
                    return new { start, room.Room.Id, Room = room.Room.Name, x.Subject, x.Kind, x.Occupants };
                });
            });
        }).Where(x => x.start >= now && x.start <= now.AddHours(24)).OrderBy(x => x.start).Take(100);
        return Ok(upcoming);
    }
}

public sealed record NotificationState([property: Required, RegularExpression("read|unread|acknowledged")] string Status);
