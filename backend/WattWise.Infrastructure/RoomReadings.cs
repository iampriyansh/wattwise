using Microsoft.EntityFrameworkCore;
using WattWise.Domain;

namespace WattWise.Infrastructure;

public static class RoomReadings
{
    public static Task<int> Upsert(WattWiseDbContext db, EnergyReading reading, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "EnergyReadings" ("Id","RoomId","Hour","Source","HvacKwh","LightingKwh","EquipmentKwh","IndoorC")
            VALUES ({reading.Id},{reading.RoomId},{reading.Hour},{reading.Source},{reading.HvacKwh},{reading.LightingKwh},{reading.EquipmentKwh},{reading.IndoorC})
            ON CONFLICT ("RoomId","Hour","Source") DO UPDATE SET "HvacKwh" = EXCLUDED."HvacKwh",
                "LightingKwh" = EXCLUDED."LightingKwh", "EquipmentKwh" = EXCLUDED."EquipmentKwh", "IndoorC" = EXCLUDED."IndoorC"
            """, ct);
}
