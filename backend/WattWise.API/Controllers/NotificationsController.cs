using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/notifications"), Authorize]
public sealed class NotificationsController(WattWiseDbContext db, OperatingSchedules schedules) : ControllerBase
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
    public async Task<IActionResult> Upcoming(CancellationToken ct) =>
        Ok((await schedules.Upcoming(DateTimeOffset.UtcNow, ct)).Take(100));
}

public sealed record NotificationState([Required, RegularExpression("read|unread|acknowledged")] string Status);
