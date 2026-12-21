using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API;

public sealed class RoomContext
{
    public required Room Room { get; init; }
    public required Floor Floor { get; init; }
    public required Building Building { get; init; }
    public required Campus Campus { get; init; }
    public TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(Campus.TimeZone);

    public static Task<RoomContext?> Find(WattWiseDbContext db, Guid roomId, CancellationToken ct) =>
        Query(db).Where(x => x.Room.Id == roomId).FirstOrDefaultAsync(ct);

    public static IQueryable<RoomContext> Query(WattWiseDbContext db) =>
        from room in db.Set<Room>()
        join floor in db.Set<Floor>() on room.FloorId equals floor.Id
        join building in db.Buildings on floor.BuildingId equals building.Id
        join campus in db.Set<Campus>() on building.CampusId equals (Guid?)campus.Id
        select new RoomContext { Room = room, Floor = floor, Building = building, Campus = campus };

    public async Task<RoomHour[]> Occupancy(WattWiseDbContext db, DateOnly date, CancellationToken ct)
    {
        return (await OccupancyFor(db, [Room.Id], date, Zone, ct))[Room.Id];
    }

    public static async Task<Dictionary<Guid, RoomHour[]>> OccupancyFor(WattWiseDbContext db, Guid[] roomIds,
        DateOnly date, TimeZoneInfo zone, CancellationToken ct)
    {
        if (roomIds.Length == 0) return [];
        var start = RoomSchedule.Midnight(date, zone);
        var end = RoomSchedule.Midnight(date.AddDays(1), zone);
        var day = (int)date.DayOfWeek;
        var slots = await db.Set<TimetableSlot>().AsNoTracking().Where(x => roomIds.Contains(x.RoomId) &&
            (x.Date == date || (x.Date == null && x.Weekday == day))).ToListAsync(ct);
        var records = await db.Set<OccupancyRecord>().AsNoTracking().Where(x => roomIds.Contains(x.RoomId) &&
            x.Hour >= start && x.Hour < end).ToListAsync(ct);
        var schedules = slots.ToLookup(x => x.RoomId);
        var observations = records.ToLookup(x => x.RoomId);
        return roomIds.ToDictionary(id => id, id => RoomSchedule.Estimate(date, zone, schedules[id].ToArray(), observations[id].ToArray()));
    }
}
