using Chandanala.ERP.Infrastructure.Persistence.Seed;

namespace Chandanala.ERP.Infrastructure.Tests.Persistence;

public sealed class MedicineClassificationSeederTests
{
    [Fact]
    public void BaselineDefinitions_ShouldContainAllRequiredCodes()
    {
        var dosageCodes = MedicineClassificationSeeder.GetBaselineDosageForms().Select(x => x.Code).ToList();
        var routeCodes = MedicineClassificationSeeder.GetBaselineRoutesOfAdministration().Select(x => x.Code).ToList();
        var releaseCodes = MedicineClassificationSeeder.GetBaselineReleaseTypes().Select(x => x.Code).ToList();
        var packagingCodes = MedicineClassificationSeeder.GetBaselinePackagingTypes().Select(x => x.Code).ToList();

        Assert.Equal(
            ["TAB", "CAP", "INJ", "SYP", "SUS", "DROPS", "OINT", "CRM", "GEL", "LOT", "PWD", "SACH", "INH", "RESP", "SUP", "PESS", "PATCH", "LIQ", "SURG", "DEVICE"],
            dosageCodes);
        Assert.Equal(
            ["ORAL", "IV", "IM", "SC", "ID", "TOPICAL", "OPHTHALMIC", "OTIC", "NASAL", "INHALATION", "RECTAL", "VAGINAL", "TRANSDERMAL"],
            routeCodes);
        Assert.Equal(
            ["IR", "SR", "ER", "CR", "MR", "DR", "EC", "ODT", "MD", "CHEW", "DISP", "EFF"],
            releaseCodes);
        Assert.Equal(
            ["STRIP", "BLISTER", "BOTTLE", "VIAL", "AMP", "PFS", "TUBE", "SACHET", "JAR", "BOX", "ROLL", "PACK"],
            packagingCodes);
    }

    [Fact]
    public void GetMissing_ShouldSkipExistingCodesCaseInsensitively()
    {
        Assert.Equal(18, MedicineClassificationSeeder.GetMissingDosageForms(["tab", "Cap"]).Count);
        Assert.Equal(11, MedicineClassificationSeeder.GetMissingRoutesOfAdministration(["oral", "IV"]).Count);
        Assert.Equal(10, MedicineClassificationSeeder.GetMissingReleaseTypes(["ir", "Sr"]).Count);
        Assert.Equal(10, MedicineClassificationSeeder.GetMissingPackagingTypes(["strip", "PACK"]).Count);
    }
}
