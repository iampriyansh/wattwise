using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using WattWise.API;
using WattWise.Infrastructure;
using WattWise.Infrastructure.Migrations;
using Xunit;

namespace WattWise.Tests;

public sealed class CampusSchemaTests
{
    [Fact]
    public void GeneratesUpgradeAndDowngradeWithoutRemovingExistingBuildingRecords()
    {
        using var db = Context();
        var migrator = db.GetService<IMigrator>();
        var up = migrator.GenerateScript(toMigration: "20261221000200_CampusOperations");
        Assert.Contains("CREATE TABLE \"Rooms\"", up);
        Assert.Contains("UPDATE \"Buildings\"", up);
        Assert.Contains("CREATE TABLE \"EnergyReadings\"", up);
        var down = string.Join("\n", new CampusOperations().DownOperations.OfType<SqlOperation>().Select(x => x.Sql));
        Assert.Contains("DROP TABLE \"Rooms\"", down);
        Assert.Contains("DROP COLUMN \"CampusId\"", down);
        Assert.DoesNotContain("DROP TABLE \"Buildings\"", down);
    }

    [Fact]
    public void CampusQueriesTranslateToPostgresJoins()
    {
        using var db = Context();
        var campusId = Guid.NewGuid();
        var statement = RoomContext.Query(db).AsNoTracking().Where(x => x.Campus.Id == campusId)
            .Select(x => x.Room.Id).ToQueryString();
        Assert.Contains("JOIN \"Floors\"", statement);
        Assert.Contains("JOIN \"Buildings\"", statement);
        Assert.Contains("JOIN \"Campuses\"", statement);
        Assert.Contains("WHERE", statement);
    }

    private static WattWiseDbContext Context() => new(
        new DbContextOptionsBuilder<WattWiseDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused").Options);
}
