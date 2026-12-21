using System.ComponentModel.DataAnnotations;

namespace WattWise.Domain;

public interface CampusRecord
{
    Guid Id { get; set; }
}

public sealed class Campus : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, StringLength(160)] public string Name { get; set; } = "";
    [Required, StringLength(100)] public string TimeZone { get; set; } = "UTC";
    [Range(-90d, 90d)] public double Latitude { get; set; }
    [Range(-180d, 180d)] public double Longitude { get; set; }
    public bool WeatherEnabled { get; set; }
    [RegularExpression("[A-Z]{3}")] public string Currency { get; set; } = "INR";
    public bool Synthetic { get; set; }
}

public sealed class Floor : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BuildingId { get; set; }
    [Range(-20, 200)] public int Level { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
}

public sealed class Room : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FloorId { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = "";
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [RegularExpression("classroom|lab|library|auditorium|hostel|office")] public string Type { get; set; } = "classroom";
    [Range(1d, 100000d)] public double AreaM2 { get; set; }
    [Range(1, 100000)] public int Capacity { get; set; }
    [Range(0, 23)] public int OpenHour { get; set; } = 8;
    [Range(1, 24)] public int CloseHour { get; set; } = 18;
    [Range(16d, 31d)] public double MinComfortC { get; set; } = 22;
    [Range(17d, 32d)] public double MaxComfortC { get; set; } = 26;
}

public sealed class Equipment : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [RegularExpression("hvac|lighting|computer|other")] public string Category { get; set; } = "other";
    [Range(1, 10000)] public int Quantity { get; set; } = 1;
    [Range(0.001, 10000)] public double RatedKw { get; set; }
}

public sealed class TimetableSlot : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    [Range(0, 6)] public int Weekday { get; set; }
    public DateOnly? Date { get; set; }
    [Required, RegularExpression("class|event|holiday")] public string Kind { get; set; } = "class";
    [Required, StringLength(160)] public string Subject { get; set; } = "";
    [StringLength(160)] public string Faculty { get; set; } = "";
    [Range(0, 1439)] public int StartMinute { get; set; }
    [Range(1, 1440)] public int EndMinute { get; set; }
    [Range(0, 100000)] public int Occupants { get; set; }
}

public sealed class OccupancyRecord : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public DateTimeOffset Hour { get; set; }
    [Range(0, 100000)] public int Count { get; set; }
    [RegularExpression("override|measured|synthetic")] public string Source { get; set; } = "override";
}

public sealed class EnergyReading : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public DateTimeOffset Hour { get; set; }
    [RegularExpression("measured|estimated|simulated|synthetic")] public string Source { get; set; } = "measured";
    [Range(0d, 1000000d)] public double HvacKwh { get; set; }
    [Range(0d, 1000000d)] public double LightingKwh { get; set; }
    [Range(0d, 1000000d)] public double EquipmentKwh { get; set; }
    [Range(-40d, 85d)] public double? IndoorC { get; set; }
}

public sealed class WeatherReading : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CampusId { get; set; }
    public DateTimeOffset Hour { get; set; }
    public double OutdoorC { get; set; }
    public double Humidity { get; set; }
    public int? ConditionCode { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
}

public sealed class Recommendation : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public DateOnly Date { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Status { get; set; } = "pending";
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string WeatherSource { get; set; } = "";
    public double BaselineKwh { get; set; }
    public double OptimizedKwh { get; set; }
    public double CostSavings { get; set; }
    public double CarbonSavingsKg { get; set; }
    public string Currency { get; set; } = "";
    public int ComfortableHours { get; set; }
    public int OccupiedHours { get; set; }
    public string ResultJson { get; set; } = "";
}

public sealed class AnomalyAlert : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public DateTimeOffset Hour { get; set; }
    public string Source { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Evidence { get; set; } = "";
    public string Action { get; set; } = "";
}

public sealed class Notification : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public Guid? RoomId { get; set; }
    public string? EventKey { get; set; }
}

public sealed class NotificationReceipt : CampusRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NotificationId { get; set; }
    public string UserId { get; set; } = "";
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
}
