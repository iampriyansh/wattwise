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
        var start = RoomSchedule.Midnight(date, Zone);
        var end = RoomSchedule.Midnight(date.AddDays(1), Zone);
        var day = (int)date.DayOfWeek;
        var slots = await db.Set<TimetableSlot>().Where(x => x.RoomId == Room.Id &&
            (x.Date == date || (x.Date == null && x.Weekday == day))).ToListAsync(ct);
        var records = await db.Set<OccupancyRecord>().Where(x => x.RoomId == Room.Id &&
            x.Hour >= start && x.Hour < end).ToListAsync(ct);
        return RoomSchedule.Estimate(date, Zone, slots, records);
    }
}
