using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seed;

public static class MasterDataSeeder
{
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

        if (!await db.UnitOfMeasures.AnyAsync())
        {
            db.UnitOfMeasures.AddRange(
                UnitOfMeasure.Create("TAB", "Tablet"),
                UnitOfMeasure.Create("CAP", "Capsule"),
                UnitOfMeasure.Create("ML", "Millilitre"),
                UnitOfMeasure.Create("G", "Gram"),
                UnitOfMeasure.Create("MG", "Milligram"),
                UnitOfMeasure.Create("PCS", "Piece"),
                UnitOfMeasure.Create("DOSE", "Dose"),
                UnitOfMeasure.Create("IU", "International Unit")
            );
        }

        await db.SaveChangesAsync();
    }
}

