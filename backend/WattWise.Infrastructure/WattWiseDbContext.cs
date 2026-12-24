using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WattWise.Domain;

namespace WattWise.Infrastructure;

public sealed class WattWiseUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class WattWiseDbContext(DbContextOptions<WattWiseDbContext> options)
    : IdentityDbContext<WattWiseUser>(options)
{
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<SimulationScenario> Scenarios => Set<SimulationScenario>();
    public DbSet<ModelArtifact> ModelArtifacts => Set<ModelArtifact>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        CampusModel.Configure(builder);
        builder.Entity<WattWiseUser>().Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
        builder.Entity<WattWiseUser>().HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("EmailIndex");
        builder.Entity<Building>(entity =>
        {
            entity.HasIndex(x => new { x.Campus, x.Code }).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Campus).HasMaxLength(160).IsRequired();
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Building_Hours", "\"OpenHour\" >= 0 AND \"CloseHour\" <= 24 AND \"OpenHour\" < \"CloseHour\"");
                table.HasCheckConstraint("CK_Building_Capacity", "\"FloorAreaM2\" > 0 AND \"OccupancyCapacity\" >= 0 AND \"HvacCapacityKwh\" >= 0 AND \"TariffPerKwh\" >= 0 AND \"CarbonKgPerKwh\" >= 0");
            });
        });
        builder.Entity<SimulationScenario>(entity =>
        {
            entity.ToTable("SimulationScenarios");
            entity.HasIndex(x => new { x.BuildingId, x.CreatedAt });
            entity.HasOne<Building>().WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WattWiseUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired();
        });
        builder.Entity<ModelArtifact>(entity =>
        {
            entity.HasKey(x => x.Name);
            entity.Property(x => x.Name).HasMaxLength(80);
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DatasetSource).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Data).HasColumnType("bytea").IsRequired();
        });
    }
}
