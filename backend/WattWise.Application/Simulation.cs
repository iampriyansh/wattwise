using FluentValidation;

namespace WattWise.Application;

public sealed record SimulationRequest(Guid BuildingId, string Name, double OutdoorPeakC, double InitialIndoorC,
    int Occupants, double TargetC, double MinComfortC, double MaxComfortC,
    int OpenHour = 8, int CloseHour = 18, double HvacCapacityKwh = 55, double TariffPerKwh = 8, double CarbonKgPerKwh = 0.7);
public sealed record CreateBuildingRequest(string Code, string Name, string Campus, double FloorAreaM2,
    int OccupancyCapacity, int OpenHour = 8, int CloseHour = 18, double HvacCapacityKwh = 55,
    double TariffPerKwh = 8, double CarbonKgPerKwh = 0.7, Guid? CampusId = null);
public sealed record SimulationResult(string ScenarioId, double BaselineEnergyKwh, double OptimizedEnergyKwh,
    double PredictedIndoorC, int HvacStartHour, int HvacEndHour, bool OccupancyBasedLighting,
    string ModelSource, string[] Limitations);

public interface ISimulationService
{
    Task<SimulationResult> RunAsync(SimulationRequest request, string userId, CancellationToken cancellationToken);
}

public interface IMlOperations
{
    Task<System.Text.Json.JsonElement> TrainThermalAsync(byte[] data, string fileName, CancellationToken cancellationToken);
    Task<System.Text.Json.JsonElement> ForecastAshraeAsync(byte[] train, string trainName, byte[] weather, string weatherName,
        byte[]? metadata, string metadataName, int buildingId, int? siteId, CancellationToken cancellationToken);
    Task<string> GetThermalVersionAsync(CancellationToken cancellationToken);
    Task RestoreThermalAsync(byte[] artifact, string sha256, CancellationToken cancellationToken);
}

public sealed class CreateBuildingValidator : AbstractValidator<CreateBuildingRequest>
{
    public CreateBuildingValidator()
    {
        RuleFor(x => x.Code).Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(40);
        RuleFor(x => x.Name).Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(160);
        RuleFor(x => x.Campus).Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(160).When(x => x.CampusId is null);
        RuleFor(x => x.FloorAreaM2).GreaterThan(0).LessThanOrEqualTo(1_000_000);
        RuleFor(x => x.OccupancyCapacity).InclusiveBetween(0, 100_000);
        RuleFor(x => x.OpenHour).InclusiveBetween(0, 23);
        RuleFor(x => x.CloseHour).InclusiveBetween(1, 24).GreaterThan(x => x.OpenHour);
        RuleFor(x => x.HvacCapacityKwh).InclusiveBetween(0, 100_000);
        RuleFor(x => x.TariffPerKwh).InclusiveBetween(0, 100_000);
        RuleFor(x => x.CarbonKgPerKwh).InclusiveBetween(0, 100);
    }
}

public sealed class SimulationRequestValidator : AbstractValidator<SimulationRequest>
{
    public SimulationRequestValidator()
    {
        RuleFor(x => x.BuildingId).NotEmpty();
        RuleFor(x => x.Name).Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(160);
        RuleFor(x => x.OutdoorPeakC).InclusiveBetween(15, 50);
        RuleFor(x => x.InitialIndoorC).InclusiveBetween(15, 40);
        RuleFor(x => x.Occupants).InclusiveBetween(0, 100_000);
        RuleFor(x => x.TargetC).InclusiveBetween(18, 32);
        RuleFor(x => x.MinComfortC).LessThan(x => x.MaxComfortC);
        RuleFor(x => x.MaxComfortC).InclusiveBetween(19, 32);
        RuleFor(x => x.OpenHour).InclusiveBetween(0, 23);
        RuleFor(x => x.CloseHour).InclusiveBetween(1, 24).GreaterThan(x => x.OpenHour);
        RuleFor(x => x.HvacCapacityKwh).InclusiveBetween(0, 100_000);
        RuleFor(x => x.TariffPerKwh).InclusiveBetween(0, 100_000);
        RuleFor(x => x.CarbonKgPerKwh).InclusiveBetween(0, 100);
    }
}
