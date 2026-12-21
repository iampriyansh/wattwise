using WattWise.Domain;

namespace WattWise.Application;

public sealed record RoomHour(DateTimeOffset Hour, int Scheduled, int? Measured, int? Override,
    int? Synthetic, int Effective, string Source, int ScheduledPeak);

public static class RoomSchedule
{
    public static bool Conflicts(TimetableSlot first, TimetableSlot second, IReadOnlyCollection<TimetableSlot>? holidays = null)
    {
        if (first.RoomId != second.RoomId || first.Kind == "holiday" || second.Kind == "holiday" ||
            first.StartMinute >= second.EndMinute || second.StartMinute >= first.EndMinute) return false;
        var date = first.Date ?? second.Date;
        if (date.HasValue && (first.Kind == "class") != (second.Kind == "class") &&
            holidays?.Any(x => x.Kind == "holiday" && x.RoomId == first.RoomId && x.Date == date) == true) return false;
        if (first.Date.HasValue && second.Date.HasValue) return first.Date == second.Date;
        return (int?)first.Date?.DayOfWeek is int firstDay ? firstDay == second.Weekday
            : (int?)second.Date?.DayOfWeek is int secondDay ? secondDay == first.Weekday
            : first.Weekday == second.Weekday;
    }

    public static DateTimeOffset Midnight(DateOnly date, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
    }

    public static RoomHour[] Estimate(DateOnly date, TimeZoneInfo zone, IReadOnlyList<TimetableSlot> slots,
        IReadOnlyList<OccupancyRecord> records)
    {
        var start = Midnight(date, zone);
        var end = Midnight(date.AddDays(1), zone);
        var entries = slots.Where(x => x.Date == date || (x.Date is null && x.Weekday == (int)date.DayOfWeek)).ToArray();
        var holiday = entries.Any(x => x.Kind == "holiday");
        var scheduledEntries = entries.Where(x => x.Kind == "event" || (x.Kind == "class" && !holiday)).ToArray();
        var hours = new List<RoomHour>();
        for (var hour = start; hour < end; hour = hour.AddHours(1))
        {
            var personMinutes = 0;
            var peak = 0;
            var minutes = Math.Min(60, (int)(end - hour).TotalMinutes);
            for (var minute = 0; minute < minutes; minute++)
            {
                var local = TimeZoneInfo.ConvertTime(hour.AddMinutes(minute), zone);
                var localMinute = local.Hour * 60 + local.Minute;
                var count = scheduledEntries.FirstOrDefault(x => x.StartMinute <= localMinute && localMinute < x.EndMinute)?.Occupants ?? 0;
                personMinutes += count;
                peak = Math.Max(peak, count);
            }
            var scheduled = (int)Math.Round((double)personMinutes / minutes, MidpointRounding.AwayFromZero);
            var observations = records.Where(x => x.Hour == hour).ToArray();
            var manual = observations.FirstOrDefault(x => x.Source == "override")?.Count;
            var measured = observations.FirstOrDefault(x => x.Source == "measured")?.Count;
            var synthetic = observations.FirstOrDefault(x => x.Source == "synthetic")?.Count;
            var source = manual.HasValue ? "override" : measured.HasValue ? "measured" : synthetic.HasValue ? "synthetic" : "scheduled";
            hours.Add(new RoomHour(hour, scheduled, measured, manual, synthetic, manual ?? measured ?? synthetic ?? scheduled, source, peak));
        }
        return hours.ToArray();
    }
}
