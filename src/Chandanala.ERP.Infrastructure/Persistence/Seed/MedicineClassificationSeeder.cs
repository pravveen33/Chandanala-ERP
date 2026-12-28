using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seed;

public static class MedicineClassificationSeeder
{
    private static readonly (string Code, string Name)[] DosageFormDefinitions =
    [
        ("TAB", "Tablet"),
        ("CAP", "Capsule"),
        ("INJ", "Injection"),
        ("SYP", "Syrup"),
        ("SUS", "Suspension"),
        ("DROPS", "Drops"),
        ("OINT", "Ointment"),
        ("CRM", "Cream"),
        ("GEL", "Gel"),
        ("LOT", "Lotion"),
        ("PWD", "Powder"),
        ("SACH", "Sachet"),
        ("INH", "Inhaler"),
        ("RESP", "Respule"),
        ("SUP", "Suppository"),
        ("PESS", "Pessary"),
        ("PATCH", "Patch"),
        ("LIQ", "Liquid"),
        ("SURG", "Surgical"),
        ("DEVICE", "Device")
    ];

    private static readonly (string Code, string Name)[] RouteDefinitions =
    [
        ("ORAL", "Oral"),
        ("IV", "Intravenous"),
        ("IM", "Intramuscular"),
        ("SC", "Subcutaneous"),
        ("ID", "Intradermal"),
        ("TOPICAL", "Topical"),
        ("OPHTHALMIC", "Ophthalmic"),
        ("OTIC", "Otic"),
        ("NASAL", "Nasal"),
        ("INHALATION", "Inhalation"),
        ("RECTAL", "Rectal"),
        ("VAGINAL", "Vaginal"),
        ("TRANSDERMAL", "Transdermal")
    ];

    private static readonly (string Code, string Name)[] ReleaseTypeDefinitions =
    [
        ("IR", "Immediate Release"),
        ("SR", "Sustained Release"),
        ("ER", "Extended Release"),
        ("CR", "Controlled Release"),
        ("MR", "Modified Release"),
        ("DR", "Delayed Release"),
        ("EC", "Enteric Coated"),
        ("ODT", "Orally Disintegrating Tablet"),
        ("MD", "Mouth Dissolving"),
        ("CHEW", "Chewable"),
        ("DISP", "Dispersible"),
        ("EFF", "Effervescent")
    ];

    private static readonly (string Code, string Name)[] PackagingTypeDefinitions =
    [
        ("STRIP", "Strip"),
        ("BLISTER", "Blister"),
        ("BOTTLE", "Bottle"),
        ("VIAL", "Vial"),
        ("AMP", "Ampoule"),
        ("PFS", "Pre-filled Syringe"),
        ("TUBE", "Tube"),
        ("SACHET", "Sachet"),
        ("JAR", "Jar"),
        ("BOX", "Box"),
        ("ROLL", "Roll"),
        ("PACK", "Pack")
    ];

    public static IReadOnlyList<DosageForm> GetBaselineDosageForms() =>
        DosageFormDefinitions.Select(d => DosageForm.Create(d.Code, d.Name)).ToList();

    public static IReadOnlyList<RouteOfAdministration> GetBaselineRoutesOfAdministration() =>
        RouteDefinitions.Select(d => RouteOfAdministration.Create(d.Code, d.Name)).ToList();

    public static IReadOnlyList<ReleaseType> GetBaselineReleaseTypes() =>
        ReleaseTypeDefinitions.Select(d => ReleaseType.Create(d.Code, d.Name)).ToList();

    public static IReadOnlyList<PackagingType> GetBaselinePackagingTypes() =>
        PackagingTypeDefinitions.Select(d => PackagingType.Create(d.Code, d.Name)).ToList();

    public static IReadOnlyList<DosageForm> GetMissingDosageForms(IEnumerable<string> existingCodes)
    {
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        return GetBaselineDosageForms().Where(x => !existingSet.Contains(x.Code)).ToList();
    }

    public static IReadOnlyList<RouteOfAdministration> GetMissingRoutesOfAdministration(IEnumerable<string> existingCodes)
    {
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        return GetBaselineRoutesOfAdministration().Where(x => !existingSet.Contains(x.Code)).ToList();
    }

    public static IReadOnlyList<ReleaseType> GetMissingReleaseTypes(IEnumerable<string> existingCodes)
    {
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        return GetBaselineReleaseTypes().Where(x => !existingSet.Contains(x.Code)).ToList();
    }

    public static IReadOnlyList<PackagingType> GetMissingPackagingTypes(IEnumerable<string> existingCodes)
    {
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        return GetBaselinePackagingTypes().Where(x => !existingSet.Contains(x.Code)).ToList();
    }

    public static async Task<int> SeedAsync(ICatalogDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var added = 0;

        var existingDosageForms = await db.DosageForms
            .AsNoTracking()
            .Select(x => x.Code)
            .ToListAsync(cancellationToken);
        var missingDosageForms = GetMissingDosageForms(existingDosageForms);
        if (missingDosageForms.Count > 0)
        {
            db.DosageForms.AddRange(missingDosageForms);
            added += missingDosageForms.Count;
        }

        var existingRoutes = await db.RoutesOfAdministration
            .AsNoTracking()
            .Select(x => x.Code)
            .ToListAsync(cancellationToken);
        var missingRoutes = GetMissingRoutesOfAdministration(existingRoutes);
        if (missingRoutes.Count > 0)
        {
            db.RoutesOfAdministration.AddRange(missingRoutes);
            added += missingRoutes.Count;
        }

        var existingReleaseTypes = await db.ReleaseTypes
            .AsNoTracking()
            .Select(x => x.Code)
            .ToListAsync(cancellationToken);
        var missingReleaseTypes = GetMissingReleaseTypes(existingReleaseTypes);
        if (missingReleaseTypes.Count > 0)
        {
            db.ReleaseTypes.AddRange(missingReleaseTypes);
            added += missingReleaseTypes.Count;
        }

        var existingPackagingTypes = await db.PackagingTypes
            .AsNoTracking()
            .Select(x => x.Code)
            .ToListAsync(cancellationToken);
        var missingPackagingTypes = GetMissingPackagingTypes(existingPackagingTypes);
        if (missingPackagingTypes.Count > 0)
        {
            db.PackagingTypes.AddRange(missingPackagingTypes);
            added += missingPackagingTypes.Count;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return added;
    }
}
