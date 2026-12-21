using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using WattWise.Infrastructure;

#nullable disable

namespace WattWise.Infrastructure.Migrations;

[DbContext(typeof(WattWiseDbContext))]
[Migration("202612210001_Initial")]
public sealed class Initial : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable(name: "AspNetRoles", columns: t => new
        {
            Id = t.Column<string>(type: "text", nullable: false),
            Name = t.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
            NormalizedName = t.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
            ConcurrencyStamp = t.Column<string>(type: "text", nullable: true)
        }, constraints: c => c.PrimaryKey("PK_AspNetRoles", x => x.Id));
        m.CreateTable(name: "AspNetUsers", columns: t => new
        {
            Id = t.Column<string>(type: "text", nullable: false),
            DisplayName = t.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
            UserName = t.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
            NormalizedUserName = t.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
            Email = t.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
            NormalizedEmail = t.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
            EmailConfirmed = t.Column<bool>(type: "boolean", nullable: false),
            PasswordHash = t.Column<string>(type: "text", nullable: true),
            SecurityStamp = t.Column<string>(type: "text", nullable: true),
            ConcurrencyStamp = t.Column<string>(type: "text", nullable: true),
            PhoneNumber = t.Column<string>(type: "text", nullable: true),
            PhoneNumberConfirmed = t.Column<bool>(type: "boolean", nullable: false),
            TwoFactorEnabled = t.Column<bool>(type: "boolean", nullable: false),
            LockoutEnd = t.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            LockoutEnabled = t.Column<bool>(type: "boolean", nullable: false),
            AccessFailedCount = t.Column<int>(type: "integer", nullable: false)
        }, constraints: c => c.PrimaryKey("PK_AspNetUsers", x => x.Id));
        m.CreateTable(name: "Buildings", columns: t => new
        {
            Id = t.Column<Guid>(type: "uuid", nullable: false), Campus = t.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
            Code = t.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false), Name = t.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
            FloorAreaM2 = t.Column<double>(type: "double precision", nullable: false), OccupancyCapacity = t.Column<int>(type: "integer", nullable: false),
            OpenHour = t.Column<int>(type: "integer", nullable: false), CloseHour = t.Column<int>(type: "integer", nullable: false),
            HvacCapacityKwh = t.Column<double>(type: "double precision", nullable: false), TariffPerKwh = t.Column<double>(type: "double precision", nullable: false), CarbonKgPerKwh = t.Column<double>(type: "double precision", nullable: false),
            CreatedAt = t.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
        }, constraints: c => { c.PrimaryKey("PK_Buildings", x => x.Id); c.CheckConstraint("CK_Building_Hours", "\"OpenHour\" >= 0 AND \"CloseHour\" <= 24 AND \"OpenHour\" < \"CloseHour\""); c.CheckConstraint("CK_Building_Capacity", "\"FloorAreaM2\" > 0 AND \"OccupancyCapacity\" >= 0 AND \"HvacCapacityKwh\" >= 0 AND \"TariffPerKwh\" >= 0 AND \"CarbonKgPerKwh\" >= 0"); });
        m.CreateTable(name: "SimulationScenarios", columns: t => new
        {
            Id = t.Column<Guid>(type: "uuid", nullable: false), BuildingId = t.Column<Guid>(type: "uuid", nullable: false),
            Name = t.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
            CreatedByUserId = t.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
            InputsJson = t.Column<string>(type: "text", nullable: false), ResultJson = t.Column<string>(type: "text", nullable: false),
            IsApproved = t.Column<bool>(type: "boolean", nullable: false), CreatedAt = t.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
        }, constraints: c => { c.PrimaryKey("PK_SimulationScenarios", x => x.Id); c.ForeignKey("FK_SimulationScenarios_Buildings_BuildingId", x => x.BuildingId, "Buildings", "Id", onDelete: ReferentialAction.Restrict); c.ForeignKey("FK_SimulationScenarios_AspNetUsers_CreatedByUserId", x => x.CreatedByUserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict); });
        m.CreateTable(name: "ModelArtifacts", columns: t => new
        {
            Name = t.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
            Data = t.Column<byte[]>(type: "bytea", nullable: false),
            Sha256 = t.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
            DatasetSource = t.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
            CreatedAt = t.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
        }, constraints: c => c.PrimaryKey("PK_ModelArtifacts", x => x.Name));
        m.CreateTable(name: "AspNetRoleClaims", columns: t => new { Id = t.Column<int>(type: "integer", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn), RoleId = t.Column<string>(type: "text", nullable: false), ClaimType = t.Column<string>(type: "text", nullable: true), ClaimValue = t.Column<string>(type: "text", nullable: true) }, constraints: c => { c.PrimaryKey("PK_AspNetRoleClaims", x => x.Id); c.ForeignKey("FK_AspNetRoleClaims_AspNetRoles_RoleId", x => x.RoleId, "AspNetRoles", "Id", onDelete: ReferentialAction.Cascade); });
        m.CreateTable(name: "AspNetUserClaims", columns: t => new { Id = t.Column<int>(type: "integer", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn), UserId = t.Column<string>(type: "text", nullable: false), ClaimType = t.Column<string>(type: "text", nullable: true), ClaimValue = t.Column<string>(type: "text", nullable: true) }, constraints: c => { c.PrimaryKey("PK_AspNetUserClaims", x => x.Id); c.ForeignKey("FK_AspNetUserClaims_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade); });
        m.CreateTable(name: "AspNetUserLogins", columns: t => new { LoginProvider = t.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false), ProviderKey = t.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false), ProviderDisplayName = t.Column<string>(type: "text", nullable: true), UserId = t.Column<string>(type: "text", nullable: false) }, constraints: c => { c.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey }); c.ForeignKey("FK_AspNetUserLogins_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade); });
        m.CreateTable(name: "AspNetUserRoles", columns: t => new { UserId = t.Column<string>(type: "text", nullable: false), RoleId = t.Column<string>(type: "text", nullable: false) }, constraints: c => { c.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId }); c.ForeignKey("FK_AspNetUserRoles_AspNetRoles_RoleId", x => x.RoleId, "AspNetRoles", "Id", onDelete: ReferentialAction.Cascade); c.ForeignKey("FK_AspNetUserRoles_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade); });
        m.CreateTable(name: "AspNetUserTokens", columns: t => new { UserId = t.Column<string>(type: "text", nullable: false), LoginProvider = t.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false), Name = t.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false), Value = t.Column<string>(type: "text", nullable: true) }, constraints: c => { c.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name }); c.ForeignKey("FK_AspNetUserTokens_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade); });
        m.CreateIndex("IX_AspNetRoleClaims_RoleId", "AspNetRoleClaims", "RoleId"); m.CreateIndex("RoleNameIndex", "AspNetRoles", "NormalizedName", unique: true);
        m.CreateIndex("IX_AspNetUserClaims_UserId", "AspNetUserClaims", "UserId"); m.CreateIndex("IX_AspNetUserLogins_UserId", "AspNetUserLogins", "UserId");
        m.CreateIndex("IX_AspNetUserRoles_RoleId", "AspNetUserRoles", "RoleId"); m.CreateIndex("EmailIndex", "AspNetUsers", "NormalizedEmail", unique: true);
        m.CreateIndex("UserNameIndex", "AspNetUsers", "NormalizedUserName", unique: true); m.CreateIndex("IX_Buildings_Campus_Code", "Buildings", new[] { "Campus", "Code" }, unique: true);
        m.CreateIndex("IX_SimulationScenarios_BuildingId_CreatedAt", "SimulationScenarios", new[] { "BuildingId", "CreatedAt" });
        m.CreateIndex("IX_SimulationScenarios_BuildingId", "SimulationScenarios", "BuildingId");
        m.CreateIndex("IX_SimulationScenarios_CreatedByUserId", "SimulationScenarios", "CreatedByUserId");
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("AspNetRoleClaims"); m.DropTable("AspNetUserClaims"); m.DropTable("AspNetUserLogins"); m.DropTable("AspNetUserRoles"); m.DropTable("AspNetUserTokens");
        m.DropTable("SimulationScenarios"); m.DropTable("ModelArtifacts"); m.DropTable("Buildings"); m.DropTable("AspNetRoles"); m.DropTable("AspNetUsers");
    }
}
