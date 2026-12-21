namespace WattWise.Domain;

public sealed class Building
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Campus { get; set; } = string.Empty;
    public Guid? CampusId { get; set; }
    public double FloorAreaM2 { get; set; }
    public int OccupancyCapacity { get; set; }
    public int OpenHour { get; set; } = 8;
    public int CloseHour { get; set; } = 18;
    public double HvacCapacityKwh { get; set; } = 55;
    public double TariffPerKwh { get; set; } = 8;
    public double CarbonKgPerKwh { get; set; } = 0.7;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
