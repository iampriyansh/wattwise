using WattWise.Application;
using Xunit;

namespace WattWise.Tests;

public sealed class SimulationRequestValidatorTests
{
    private readonly SimulationRequestValidator validator = new();
    private static SimulationRequest Valid() => new(Guid.NewGuid(), "Lecture building", 38, 25, 100, 23, 22, 26);

    [Fact]
    public void Accepts_valid_comfort_request() => Assert.True(validator.Validate(Valid()).IsValid);

    [Fact]
    public void Rejects_inverted_comfort_band()
    {
        var request = Valid() with { MinComfortC = 27, MaxComfortC = 25 };
        Assert.False(validator.Validate(request).IsValid);
    }

    [Fact]
    public void Rejects_negative_occupancy()
    {
        var request = Valid() with { Occupants = -1 };
        Assert.False(validator.Validate(request).IsValid);
    }
}
