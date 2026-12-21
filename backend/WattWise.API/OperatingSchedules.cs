using Microsoft.EntityFrameworkCore;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API;

public sealed record UpcomingSchedule(Guid Id, Guid SlotId, string Campus, string Room, string Subject, string Kind,
    int Occupants, DateTimeOffset Start);

public sealed class OperatingSchedules(WattWiseDbContext db)
{
    public async Task<UpcomingSchedule[]> Upcoming(DateTimeOffset now, CancellationToken ct)
    {
        var rooms = await RoomContext.Query(db).AsNoTracking().ToListAsync(ct);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var earliest = today.AddDays(-1);
        var latest = today.AddDays(2);
        var entries = (await db.Set<TimetableSlot>().AsNoTracking().Where(x => x.Date == null ||
            (x.Date >= earliest && x.Date <= latest)).ToListAsync(ct)).ToLookup(x => x.RoomId);
        var upcoming = new List<UpcomingSchedule>();
        foreach (var room in rooms)
        {
            var zone = room.Zone;
            var localDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
            for (var offset = 0; offset <= 2; offset++)
            {
                var date = localDay.AddDays(offset);
                var slots = entries[room.Room.Id].Where(x => x.Date == date ||
                    (x.Date == null && x.Weekday == (int)date.DayOfWeek)).ToArray();
                var holiday = slots.Any(x => x.Kind == "holiday");
                foreach (var entry in slots.Where(x => x.Kind == "event" || (!holiday && x.Kind == "class")))
                {
                    var local = date.ToDateTime(TimeOnly.MinValue).AddMinutes(entry.StartMinute);
                    if (zone.IsInvalidTime(local)) continue;
                    var start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
                    if (start < now || start > now.AddHours(24)) continue;
                    upcoming.Add(new(room.Room.Id, entry.Id, room.Campus.Name, room.Room.Name, entry.Subject, entry.Kind, entry.Occupants, start));
                }
            }
        }
        return upcoming.OrderBy(x => x.Start).ToArray();
    }

    public async Task Publish(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var upcoming = await Upcoming(now, ct);
        foreach (var entry in upcoming)
        {
            var title = $"Upcoming schedule in {entry.Room}";
            var detail = $"{entry.Campus} · {entry.Subject} · {entry.Start:yyyy-MM-dd HH:mm} UTC · {entry.Occupants} expected people.";
            var key = $"schedule:{entry.SlotId}:{entry.Start:O}";
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Notifications" ("Id","CreatedAt","Kind","Title","Detail","RoomId","EventKey")
                VALUES ({Guid.NewGuid()},{now},'operating schedule',{title},{detail},{entry.Id},{key})
                ON CONFLICT ("EventKey") DO NOTHING
                """, ct);
        }
    }
}

public sealed class OperatingScheduleWorker(IServiceScopeFactory scopes, ILogger<OperatingScheduleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<OperatingSchedules>().Publish(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(error, "Upcoming operating schedules could not be published");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
