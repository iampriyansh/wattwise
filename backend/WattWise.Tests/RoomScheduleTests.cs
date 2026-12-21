using WattWise.Application;
using WattWise.Domain;
using Xunit;

namespace WattWise.Tests;

public sealed class RoomScheduleTests
{
    [Fact]
    public void OccupancyUsesMinuteOverlapAndRetainsMeasurementAndOverride()
    {
        var date = new DateOnly(2026, 12, 21);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        var hour = RoomSchedule.Midnight(date, zone).AddHours(9);
        var slot = new TimetableSlot { Weekday = 1, StartMinute = 570, EndMinute = 630, Occupants = 40 };
        var hours = RoomSchedule.Estimate(date, zone, [slot],
            [new() { Hour = hour, Count = 15, Source = "measured" }, new() { Hour = hour, Count = 18, Source = "override" }]);
        Assert.Equal(20, hours[9].Scheduled);
        Assert.Equal(15, hours[9].Measured);
        Assert.Equal(18, hours[9].Effective);
        Assert.Equal("override", hours[9].Source);
        Assert.Equal(20, hours[10].Scheduled);
        Assert.Equal(30, hours[9].Hour.Minute);
    }

    [Fact]
    public void DatedHolidaySuppressesClassesAndKeepsSpecialEvents()
    {
        var date = new DateOnly(2026, 12, 21);
        var weekly = new TimetableSlot { Weekday = 1, StartMinute = 540, EndMinute = 600, Occupants = 30 };
        var holiday = new TimetableSlot { Kind = "holiday", Date = date, StartMinute = 0, EndMinute = 1440 };
        var special = new TimetableSlot { Kind = "event", Date = date, StartMinute = 600, EndMinute = 660, Occupants = 20 };
        Assert.False(RoomSchedule.Conflicts(weekly, special));
        special.StartMinute = 570;
        Assert.True(RoomSchedule.Conflicts(weekly, special));
        special.StartMinute = 600;
        var hours = RoomSchedule.Estimate(date, TimeZoneInfo.Utc, [weekly, holiday, special], []);
        Assert.Equal(0, hours[9].Scheduled);
        Assert.Equal(20, hours[10].Scheduled);
    }

    [Theory]
    [InlineData(2026, 3, 8, 23)]
    [InlineData(2026, 11, 1, 25)]
    public void DaylightSavingDaysRetainActualHourCount(int year, int month, int day, int expected)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        Assert.Equal(expected, RoomSchedule.Estimate(new(year, month, day), zone, [], []).Length);
    }
}
