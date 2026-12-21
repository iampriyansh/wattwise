using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;

namespace WattWise.API;

public sealed record EnergyTotal(double HvacKwh, double LightingKwh, double EquipmentKwh, double Cost, double CarbonKg, int ReadingCount)
{
    public double Kwh => HvacKwh + LightingKwh + EquipmentKwh;
}

public sealed record EnergyGroup(string Key, string Name, EnergyTotal Energy);
public sealed record HourlyDemand(DateTimeOffset Hour, int Occupants, int Scheduled, double? PredictedKwh, int ForecastRooms);
public sealed record OccupancyCell(Guid RoomId, string Room, DateTimeOffset Hour, int Occupants, string Source);
public sealed record CampusEnergyResult(string Source, string Currency, string TimeZone, EnergyTotal Total, EnergyGroup[] Buildings,
    EnergyGroup[] Floors, EnergyGroup[] Rooms, EnergyGroup[] Daily, EnergyGroup[] Monthly, HourlyDemand[] Forecast,
    DateOnly ForecastDate, double? PredictedDailyKwh, double SavingsKwh, double SavingsCost, double SavingsCarbonKg,
    int ComfortableHours, int OccupiedHours, AnomalyAlert[] Alerts, Recommendation[] Recommendations, OccupancyCell[] Occupancy);

public sealed class CampusEnergy(WattWiseDbContext db)
{
    private sealed record Sample(RoomContext Context, EnergyReading Reading, DateTime Local)
    {
        public double Kwh => Reading.HvacKwh + Reading.LightingKwh + Reading.EquipmentKwh;
    }

    public static bool Valid(DateOnly from, DateOnly to, string source) =>
        from >= new DateOnly(2000, 1, 1) && to <= new DateOnly(2100, 1, 1) && to.DayNumber - from.DayNumber is >= 0 and < 366 &&
        source is "measured" or "estimated" or "simulated" or "synthetic";

    public async Task<CampusEnergyResult?> Read(Guid campusId, DateOnly from, DateOnly to, Guid? buildingId, Guid? floorId,
        Guid? roomId, string source, CancellationToken ct)
    {
        var campus = await db.Set<Campus>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == campusId, ct);
        if (campus is null) return null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(campus.TimeZone);
        var contexts = await RoomContext.Query(db).AsNoTracking().Where(x => x.Campus.Id == campusId &&
            (buildingId == null || x.Building.Id == buildingId) && (floorId == null || x.Floor.Id == floorId) &&
            (roomId == null || x.Room.Id == roomId)).ToDictionaryAsync(x => x.Room.Id, ct);
        var keys = contexts.Keys.ToArray();
        var start = RoomSchedule.Midnight(from, zone);
        var end = RoomSchedule.Midnight(to.AddDays(1), zone);
        var forecastDate = to.AddDays(1);
        var lookback = RoomSchedule.Midnight(forecastDate.AddDays(-28), zone);
        var sourceReadings = await db.Set<EnergyReading>().AsNoTracking().Where(x => keys.Contains(x.RoomId) && x.Source == source &&
            x.Hour >= (lookback < start ? lookback : start) && x.Hour < end).ToListAsync(ct);
        var all = sourceReadings.Select(x => new Sample(contexts[x.RoomId], x, TimeZoneInfo.ConvertTime(x.Hour, zone).DateTime)).ToArray();
        var selected = all.Where(x => x.Reading.Hour >= start).ToArray();
        var profiles = all.Where(x => x.Reading.Hour >= lookback && x.Local.DayOfWeek == forecastDate.DayOfWeek)
            .GroupBy(x => (x.Reading.RoomId, x.Local.Hour)).ToDictionary(x => x.Key, x => x.Average(y => y.Kwh));
        var occupancy = new List<OccupancyCell>();
        var scheduled = new Dictionary<DateTimeOffset, int>();
        var projected = new Dictionary<DateTimeOffset, (double Energy, int Rooms)>();
        var forecastStart = RoomSchedule.Midnight(forecastDate, zone);
        var forecastEnd = RoomSchedule.Midnight(forecastDate.AddDays(1), zone);
        var weekday = (int)forecastDate.DayOfWeek;
        var slots = (await db.Set<TimetableSlot>().AsNoTracking().Where(x => keys.Contains(x.RoomId) &&
            (x.Date == forecastDate || (x.Date == null && x.Weekday == weekday))).ToListAsync(ct)).ToLookup(x => x.RoomId);
        var recorded = (await db.Set<OccupancyRecord>().AsNoTracking().Where(x => keys.Contains(x.RoomId) &&
            x.Hour >= forecastStart && x.Hour < forecastEnd).ToListAsync(ct)).ToLookup(x => x.RoomId);
        foreach (var context in contexts.Values.OrderBy(x => x.Building.Name).ThenBy(x => x.Room.Number))
        {
            var room = context.Room;
            foreach (var hour in RoomSchedule.Estimate(forecastDate, zone, slots[room.Id].ToArray(), recorded[room.Id].ToArray()))
            {
                occupancy.Add(new(room.Id, $"{context.Building.Code} / {room.Name}", hour.Hour, hour.Effective, hour.Source));
                scheduled[hour.Hour] = scheduled.GetValueOrDefault(hour.Hour) + hour.Scheduled;
                if (profiles.TryGetValue((room.Id, TimeZoneInfo.ConvertTime(hour.Hour, zone).Hour), out var prediction))
                {
                    var current = projected.GetValueOrDefault(hour.Hour);
                    projected[hour.Hour] = (current.Energy + prediction, current.Rooms + 1);
                }
            }
        }
        var forecast = occupancy.GroupBy(x => x.Hour).OrderBy(x => x.Key).Select(group =>
        {
            var prediction = projected.GetValueOrDefault(group.Key);
            return new HourlyDemand(group.Key, group.Sum(x => x.Occupants), scheduled[group.Key],
                prediction.Rooms > 0 ? prediction.Energy : null, prediction.Rooms);
        }).ToArray();
        var rawRecommendations = await db.Set<Recommendation>().AsNoTracking().Where(x => keys.Contains(x.RoomId) &&
            x.Date >= from && x.Date <= to && x.Status != "rejected").OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        var recommendations = rawRecommendations.DistinctBy(x => (x.RoomId, x.Date)).ToArray();
        var alerts = await db.Set<AnomalyAlert>().AsNoTracking().Where(x => keys.Contains(x.RoomId) && x.Source == source &&
            x.Hour >= start && x.Hour < end).OrderByDescending(x => x.Hour).Take(8).ToArrayAsync(ct);
        return new CampusEnergyResult(source, campus.Currency, campus.TimeZone, Total(selected),
            Group(selected, x => (x.Context.Building.Id.ToString(), x.Context.Building.Name)),
            Group(selected, x => (x.Context.Floor.Id.ToString(), $"{x.Context.Building.Code} / {x.Context.Floor.Name}")),
            Group(selected, x => (x.Context.Room.Id.ToString(), $"{x.Context.Building.Code} / {x.Context.Room.Name}")),
            Group(selected, x => (x.Local.ToString("yyyy-MM-dd"), x.Local.ToString("yyyy-MM-dd"))),
            Group(selected, x => (x.Local.ToString("yyyy-MM"), x.Local.ToString("yyyy-MM"))),
            forecast, forecastDate, forecast.Length > 0 && forecast.All(x => x.ForecastRooms == contexts.Count) ? forecast.Sum(x => x.PredictedKwh) : null,
            recommendations.Sum(x => x.BaselineKwh - x.OptimizedKwh), recommendations.Sum(x => x.CostSavings),
            recommendations.Sum(x => x.CarbonSavingsKg), recommendations.Sum(x => x.ComfortableHours),
            recommendations.Sum(x => x.OccupiedHours), alerts, recommendations.Take(8).ToArray(), occupancy.ToArray());
    }

    private static EnergyGroup[] Group(IEnumerable<Sample> rows, Func<Sample, (string Key, string Name)> selector) =>
        rows.GroupBy(selector).OrderBy(x => x.Key.Name).Select(x => new EnergyGroup(x.Key.Key, x.Key.Name, Total(x))).ToArray();

    private static EnergyTotal Total(IEnumerable<Sample> rows)
    {
        double hvac = 0, lighting = 0, equipment = 0, cost = 0, carbon = 0;
        var count = 0;
        foreach (var row in rows)
        {
            hvac += row.Reading.HvacKwh;
            lighting += row.Reading.LightingKwh;
            equipment += row.Reading.EquipmentKwh;
            cost += row.Kwh * row.Context.Building.TariffPerKwh;
            carbon += row.Kwh * row.Context.Building.CarbonKgPerKwh;
            count++;
        }
        return new(hvac, lighting, equipment, cost, carbon, count);
    }
}
