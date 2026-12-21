using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API;

public sealed class CampusDemo(WattWiseDbContext db)
{
    private static readonly Guid CampusId = Guid.Parse("9b66a74b-2b4e-495f-88f4-2d02c738dbe0");

    public async Task<Guid> Create(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(901373)", ct);
        if (await db.Set<Campus>().AnyAsync(x => x.Id == CampusId, ct)) return CampusId;
        var campus = new Campus { Id = CampusId, Name = "Greenfield University (synthetic)", Synthetic = true,
            Latitude = 28.61, Longitude = 77.21, TimeZone = "Asia/Kolkata" };
        db.Add(campus);
        var indices = new List<(Guid Id, int Index, int Seats)>();
        var index = 0;
        var names = new[] { "Academic West", "Technology Centre", "Learning Commons" };
        for (var buildingNumber = 0; buildingNumber < names.Length; buildingNumber++)
        {
            var building = new Building { CampusId = CampusId, Campus = campus.Name, Code = $"DEMO-{buildingNumber + 1}",
                Name = names[buildingNumber], FloorAreaM2 = 1200, OccupancyCapacity = 520 };
            db.Add(building);
            for (var level = 0; level < 3; level++)
            {
                var floor = new Floor { BuildingId = building.Id, Level = level, Name = level == 0 ? "Ground floor" : $"Floor {level}" };
                db.Add(floor);
                for (var unit = 0; unit < 3; unit++, index++)
                {
                    var type = index < 20 ? "classroom" : index < 25 ? "lab" : index == 25 ? "library" : "auditorium";
                    var capacity = type == "auditorium" ? 180 : type == "library" ? 90 : type == "lab" ? 35 : 55;
                    var area = type == "auditorium" ? 190 : type == "library" ? 130 : type == "lab" ? 75 : 64;
                    var number = $"{level}{unit + 1:00}";
                    var room = new Room { FloorId = floor.Id, Type = type, Number = number, Capacity = capacity, AreaM2 = area,
                        Name = $"{char.ToUpperInvariant(type[0])}{type[1..]} {number}" };
                    db.Add(room);
                    var seats = (int)(capacity * 0.75);
                    indices.Add((room.Id, index, seats));
                    db.AddRange(new Equipment { RoomId = room.Id, Category = "hvac", Name = "Split AC", Quantity = (int)Math.Ceiling(area / 38d), RatedKw = 1.9 },
                        new Equipment { RoomId = room.Id, Category = "lighting", Name = "LED fixture", Quantity = (int)(area / 5), RatedKw = 0.035 },
                        new Equipment { RoomId = room.Id, Category = "computer", Name = "Workstation", Quantity = type == "lab" ? capacity : 1, RatedKw = 0.12 },
                        new Equipment { RoomId = room.Id, Category = "other", Name = "AV and network equipment", RatedKw = 0.24 });
                    for (var day = 1; day <= 5; day++)
                        for (var block = 0; block < 2; block++)
                        {
                            var start = (block == 0 ? 9 + index % 2 : 13 + index % 2) * 60;
                            db.Add(new TimetableSlot { RoomId = room.Id, Weekday = day, StartMinute = start, EndMinute = start + 120,
                                Occupants = seats, Subject = type == "classroom" ? (block == 0 ? "Engineering Mathematics" : "Applied Science") : "Scheduled room use",
                                Faculty = type is "classroom" or "lab" ? "Demonstration faculty" : "" });
                        }
                }
            }
        }
        await db.SaveChangesAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(campus.TimeZone);
        var last = RoomSchedule.Midnight(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime), zone);
        var first = last.AddDays(-90);
        foreach (var room in indices)
        {
            var phase = room.Index % 2;
            var equipmentKw = room.Index < 20 ? 0.55 : 2.6;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                WITH timeline AS (
                    SELECT h, EXTRACT(HOUR FROM h AT TIME ZONE 'Asia/Kolkata')::int AS local_hour,
                        EXTRACT(ISODOW FROM h AT TIME ZONE 'Asia/Kolkata')::int AS weekday
                    FROM generate_series({first}::timestamptz,
                        {last}::timestamptz - INTERVAL '1 hour',
                        INTERVAL '1 hour') AS h
                ), profile AS (
                    SELECT h, local_hour, weekday <= 5 AND
                        (local_hour BETWEEN {9 + phase} AND {10 + phase} OR local_hour BETWEEN {13 + phase} AND {14 + phase}) AS occupied
                    FROM timeline
                ), energy AS (
                INSERT INTO "EnergyReadings" ("Id","RoomId","Hour","Source","HvacKwh","LightingKwh","EquipmentKwh","IndoorC")
                SELECT gen_random_uuid(), {room.Id}, h, 'synthetic',
                    CASE WHEN occupied THEN 1.55 + 0.13 * sin(EXTRACT(EPOCH FROM h) / 11300)
                        WHEN local_hour = 22 AND extract(day FROM h)::int % 7 = 0 THEN 2.4 ELSE 0 END,
                    CASE WHEN occupied THEN 0.45 ELSE 0 END,
                    CASE WHEN occupied THEN {equipmentKw} ELSE 0.035 END,
                    CASE WHEN occupied THEN 24.6 + 1.1 * sin(EXTRACT(EPOCH FROM h) / 57000)
                        ELSE 27 + 3.5 * cos((local_hour - 15) * pi() / 12) END
                FROM profile RETURNING "Id"
                )
                INSERT INTO "OccupancyRecords" ("Id","RoomId","Hour","Count","Source")
                SELECT gen_random_uuid(), {room.Id}, h, CASE WHEN occupied THEN {room.Seats} ELSE 0 END, 'synthetic'
                FROM profile
                """, ct);
        }
        await transaction.CommitAsync(ct);
        return CampusId;
    }
}
