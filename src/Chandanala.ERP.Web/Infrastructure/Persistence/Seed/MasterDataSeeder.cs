using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seed;

public static class MasterDataSeeder
{
    private static readonly (string Code, string Name)[] UnitDefinitions =
    [
        ("TAB", "Tablet"),
        ("CAP", "Capsule"),
        ("ML", "Millilitre"),
        ("G", "Gram"),
        ("MG", "Milligram"),
        ("PCS", "Piece"),
        ("DOSE", "Dose"),
        ("IU", "International Unit"),
        ("UNIT", "Unit"),
        ("PAIR", "Pair"),
        ("SYP", "Syrup"),
        ("SUS", "Suspension"),
        ("INJ", "Injection"),
        ("VIAL", "Vial"),
        ("GEL", "Gel"),
        ("OINT", "Ointment"),
        ("CREAM", "Cream"),
        ("SOAP", "Soap"),
        ("BAR", "Bar"),
        ("POWDER", "Powder"),
        ("SACHET", "Sachet"),
        ("DROPS", "Drops"),
        ("SPRAY", "Spray"),
        ("BOTTLE", "Bottle"),
        ("TUBE", "Tube")
    ];

    private static readonly (string Code, string Name)[] StorageConditionDefinitions =
    [
        ("ROOM_TEMP", "Room Temperature (15–25°C)"),
        ("COOL_DRY", "Cool & Dry Place (< 25°C)"),
        ("REFRIGERATED", "Refrigerated (2–8°C)"),
        ("DEEP_FREEZE", "Deep Freeze (-20°C)"),
        ("PROTECT_LIGHT", "Protect from Light"),
        ("KEEP_DRY", "Keep Dry / Away from Moisture")
    ];

    private static readonly (string Code, string Name)[] ScheduleDefinitions =
    [
        ("NON_SCHED", "Non-Scheduled (OTC)"),
        ("H", "Schedule H"),
        ("H1", "Schedule H1"),
        ("G", "Schedule G"),
        ("X", "Schedule X (NDPS / Restricted)"),
        ("C", "Schedule C"),
        ("C1", "Schedule C1"),
        ("K", "Schedule K")
    ];

    private static readonly (string Code, string DisplayName, decimal Quantity, string Unit, int DisplayOrder)[] PackSizeDefinitions =
    [
        ("1X1", "1*1", 1m, "UNIT", 1),
        ("1X2", "1*2", 2m, "UNIT", 2),
        ("1X3", "1*3", 3m, "UNIT", 3),
        ("1X4", "1*4", 4m, "UNIT", 4),
        ("1X5", "1*5", 5m, "UNIT", 5),
        ("1X6", "1*6", 6m, "UNIT", 6),
        ("1X7", "1*7", 7m, "UNIT", 7),
        ("1X10", "1*10", 10m, "UNIT", 10),
        ("1X14", "1*14", 14m, "UNIT", 14),
        ("1X15", "1*15", 15m, "UNIT", 15),
        ("1X20", "1*20", 20m, "UNIT", 20),
        ("1X30", "1*30", 30m, "UNIT", 30),
        ("1X60", "1*60", 60m, "UNIT", 60),
        ("1X100", "1*100", 100m, "UNIT", 100),
        ("10ML", "10ml", 10m, "ML", 110),
        ("15ML", "15ml", 15m, "ML", 115),
        ("30ML", "30ml", 30m, "ML", 130),
        ("50ML", "50ml", 50m, "ML", 150),
        ("60ML", "60ml", 60m, "ML", 160),
        ("100ML", "100ml", 100m, "ML", 200),
        ("115ML", "115ml", 115m, "ML", 215),
        ("120ML", "120ml", 120m, "ML", 220),
        ("150ML", "150ml", 150m, "ML", 250),
        ("170ML", "170ml", 170m, "ML", 270),
        ("200ML", "200ml", 200m, "ML", 300),
        ("450ML", "450ml", 450m, "ML", 450),
        ("500ML", "500ml", 500m, "ML", 500),
        ("5G", "5g", 5m, "G", 605),
        ("10G", "10g", 10m, "G", 610),
        ("15G", "15g", 15m, "G", 615),
        ("20G", "20g", 20m, "G", 620),
        ("30G", "30g", 30m, "G", 630),
        ("50G", "50g", 50m, "G", 650),
        ("100G", "100g", 100m, "G", 700),
        ("1X200GMS", "1*200gms", 200m, "G", 800),
        ("400G", "400g", 400m, "G", 840),
        ("500G", "500g", 500m, "G", 850),
        ("1KG", "1kg", 1000m, "G", 900)
    ];

    public static async Task SeedAsync(ICatalogDbContext db)
    {
        if (!await db.PackTypes.AnyAsync())
        {
            db.PackTypes.AddRange(
                PackType.Create("STRIP", "Strip"),
                PackType.Create("BOTTLE", "Bottle"),
                PackType.Create("TUBE", "Tube"),
                PackType.Create("VIAL", "Vial"),
                PackType.Create("AMPOULE", "Ampoule"),
                PackType.Create("SACHET", "Sachet"),
                PackType.Create("JAR", "Jar"),
                PackType.Create("POUCH", "Pouch"),
                PackType.Create("INHALER", "Inhaler"),
                PackType.Create("SYRINGE", "Syringe")
            );
        }

        // Idempotent code-based UnitOfMeasure seeding
        var existingUnitCodes = new HashSet<string>(
            await db.UnitOfMeasures.AsNoTracking().Select(u => u.Code).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var (code, name) in UnitDefinitions)
        {
            if (!existingUnitCodes.Contains(code))
            {
                db.UnitOfMeasures.Add(UnitOfMeasure.Create(code, name));
            }
        }

        // Idempotent code-based StorageCondition seeding
        var existingStorageCodes = new HashSet<string>(
            await db.StorageConditions.AsNoTracking().Select(s => s.Code).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var (code, name) in StorageConditionDefinitions)
        {
            if (!existingStorageCodes.Contains(code))
            {
                db.StorageConditions.Add(StorageCondition.Create(code, name));
            }
        }

        // Idempotent code-based MedicineSchedule seeding
        var existingScheduleCodes = new HashSet<string>(
            await db.MedicineSchedules.AsNoTracking().Select(s => s.Code).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var (code, name) in ScheduleDefinitions)
        {
            if (!existingScheduleCodes.Contains(code))
            {
                db.MedicineSchedules.Add(MedicineSchedule.Create(code, name));
            }
        }

        // Idempotent code-based PackSize seeding
        var existingPackSizeCodes = new HashSet<string>(
            await db.PackSizes.AsNoTracking().Select(p => p.Code).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var (code, displayName, quantity, unit, displayOrder) in PackSizeDefinitions)
        {
            if (!existingPackSizeCodes.Contains(code))
            {
                db.PackSizes.Add(new PackSize
                {
                    Id = Guid.NewGuid(),
                    Code = code,
                    DisplayName = displayName,
                    Quantity = quantity,
                    Unit = unit,
                    DisplayOrder = displayOrder,
                    IsActive = true
                });
            }
        }

        await db.SaveChangesAsync();
    }
}
