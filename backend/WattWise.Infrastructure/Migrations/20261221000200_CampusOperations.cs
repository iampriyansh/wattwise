using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace WattWise.Infrastructure.Migrations;

[DbContext(typeof(WattWiseDbContext))]
[Migration("20261221000200_CampusOperations")]
public sealed class CampusOperations : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE "Campuses" ("Id" uuid PRIMARY KEY, "Name" varchar(160) NOT NULL, "TimeZone" varchar(100) NOT NULL, "Latitude" double precision NOT NULL, "Longitude" double precision NOT NULL, "Currency" text NOT NULL, "Synthetic" boolean NOT NULL, "WeatherEnabled" boolean NOT NULL DEFAULT false, UNIQUE ("Name"));
        ALTER TABLE "Buildings" ADD COLUMN "CampusId" uuid NULL REFERENCES "Campuses" ("Id");
        INSERT INTO "Campuses" ("Id","Name","TimeZone","Latitude","Longitude","Currency","Synthetic")
        SELECT md5('wattwise-campus:' || "Campus")::uuid, "Campus", 'UTC', 0, 0, 'INR', false FROM "Buildings" GROUP BY "Campus";
        UPDATE "Buildings" b SET "CampusId" = c."Id" FROM "Campuses" c WHERE b."Campus" = c."Name";
        CREATE INDEX "IX_Buildings_CampusId" ON "Buildings" ("CampusId");
        ALTER TABLE "ModelArtifacts" ADD COLUMN "EvaluationJson" text NULL;
        CREATE TABLE "ForecastEvaluations" ("Id" uuid PRIMARY KEY, "CreatedAt" timestamptz NOT NULL, "DatasetSource" text NOT NULL, "MetricsJson" text NOT NULL);
        CREATE INDEX "IX_ForecastEvaluations_CreatedAt" ON "ForecastEvaluations" ("CreatedAt");
        CREATE TABLE "Floors" ("Id" uuid PRIMARY KEY, "BuildingId" uuid NOT NULL, "Level" integer NOT NULL, "Name" varchar(100) NOT NULL, UNIQUE ("BuildingId","Level"), FOREIGN KEY ("BuildingId") REFERENCES "Buildings" ("Id"));
        CREATE TABLE "Rooms" ("Id" uuid PRIMARY KEY, "FloorId" uuid NOT NULL, "Number" varchar(30) NOT NULL, "Name" varchar(120) NOT NULL, "Type" text NOT NULL, "AreaM2" double precision NOT NULL, "Capacity" integer NOT NULL, "OpenHour" integer NOT NULL, "CloseHour" integer NOT NULL, "MinComfortC" double precision NOT NULL, "MaxComfortC" double precision NOT NULL, UNIQUE ("FloorId","Number"), FOREIGN KEY ("FloorId") REFERENCES "Floors" ("Id"));
        CREATE TABLE "Equipment" ("Id" uuid PRIMARY KEY, "RoomId" uuid NOT NULL, "Name" varchar(120) NOT NULL, "Category" text NOT NULL, "Quantity" integer NOT NULL, "RatedKw" double precision NOT NULL, FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id"));
        CREATE INDEX "IX_Equipment_RoomId" ON "Equipment" ("RoomId");
        CREATE TABLE "TimetableSlots" ("Id" uuid PRIMARY KEY, "RoomId" uuid NOT NULL, "Weekday" integer NOT NULL, "Date" date NULL, "Kind" text NOT NULL, "Subject" varchar(160) NOT NULL, "Faculty" varchar(160) NOT NULL, "StartMinute" integer NOT NULL, "EndMinute" integer NOT NULL, "Occupants" integer NOT NULL, FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id"));
        CREATE INDEX "IX_TimetableSlots_RoomId" ON "TimetableSlots" ("RoomId");
        CREATE TABLE "OccupancyRecords" ("Id" uuid PRIMARY KEY, "RoomId" uuid NOT NULL, "Hour" timestamptz NOT NULL, "Count" integer NOT NULL, "Source" text NOT NULL, UNIQUE ("RoomId","Hour","Source"), FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id"));
        CREATE TABLE "EnergyReadings" ("Id" uuid PRIMARY KEY, "RoomId" uuid NOT NULL, "Hour" timestamptz NOT NULL, "Source" text NOT NULL, "HvacKwh" double precision NOT NULL, "LightingKwh" double precision NOT NULL, "EquipmentKwh" double precision NOT NULL, "IndoorC" double precision NULL, UNIQUE ("RoomId","Hour","Source"), FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id"));
        CREATE TABLE "WeatherReadings" ("Id" uuid PRIMARY KEY, "CampusId" uuid NOT NULL, "Hour" timestamptz NOT NULL, "OutdoorC" double precision NOT NULL, "Humidity" double precision NOT NULL, "ConditionCode" integer NULL, "FetchedAt" timestamptz NOT NULL, UNIQUE ("CampusId","Hour"), FOREIGN KEY ("CampusId") REFERENCES "Campuses" ("Id"));
        CREATE TABLE "Recommendations" ("Id" uuid PRIMARY KEY, "RoomId" uuid NOT NULL, "Date" date NOT NULL, "CreatedAt" timestamptz NOT NULL, "Status" text NOT NULL, "ReviewedBy" text NULL, "ReviewedAt" timestamptz NULL, "WeatherSource" text NOT NULL, "BaselineKwh" double precision NOT NULL, "OptimizedKwh" double precision NOT NULL, "CostSavings" double precision NOT NULL, "CarbonSavingsKg" double precision NOT NULL, "Currency" text NOT NULL, "ComfortableHours" integer NOT NULL, "OccupiedHours" integer NOT NULL, "ResultJson" text NOT NULL, FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id"));
        CREATE INDEX "IX_Recommendations_RoomId" ON "Recommendations" ("RoomId");
        CREATE TABLE "AnomalyAlerts" ("Id" uuid PRIMARY KEY, "RoomId" uuid NOT NULL, "Hour" timestamptz NOT NULL, "Source" text NOT NULL, "Kind" text NOT NULL, "Severity" text NOT NULL, "Evidence" text NOT NULL, "Action" text NOT NULL, UNIQUE ("RoomId","Hour","Source","Kind"), FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id"));
        CREATE TABLE "Notifications" ("Id" uuid PRIMARY KEY, "CreatedAt" timestamptz NOT NULL, "Kind" text NOT NULL, "Title" text NOT NULL, "Detail" text NOT NULL, "RoomId" uuid NULL, "EventKey" text NULL UNIQUE, FOREIGN KEY ("RoomId") REFERENCES "Rooms" ("Id"));
        CREATE INDEX "IX_Notifications_RoomId" ON "Notifications" ("RoomId");
        CREATE TABLE "NotificationReceipts" ("Id" uuid PRIMARY KEY, "NotificationId" uuid NOT NULL, "UserId" text NOT NULL, "ReadAt" timestamptz NULL, "AcknowledgedAt" timestamptz NULL, UNIQUE ("NotificationId","UserId"), FOREIGN KEY ("NotificationId") REFERENCES "Notifications" ("Id") ON DELETE CASCADE, FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE);
        CREATE INDEX "IX_NotificationReceipts_UserId" ON "NotificationReceipts" ("UserId");
        """);

    protected override void Down(MigrationBuilder migration) => migration.Sql("""
        DROP TABLE "NotificationReceipts";
        DROP TABLE "Notifications";
        DROP TABLE "AnomalyAlerts";
        DROP TABLE "Recommendations";
        DROP TABLE "WeatherReadings";
        DROP TABLE "EnergyReadings";
        DROP TABLE "OccupancyRecords";
        DROP TABLE "TimetableSlots";
        DROP TABLE "Equipment";
        DROP TABLE "Rooms";
        DROP TABLE "Floors";
        ALTER TABLE "Buildings" DROP COLUMN "CampusId";
        ALTER TABLE "ModelArtifacts" DROP COLUMN "EvaluationJson";
        DROP TABLE "ForecastEvaluations";
        DROP TABLE "Campuses";
        """);
}
