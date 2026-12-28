using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Medicines.Entities;

namespace Chandanala.ERP.Domain.Tests.Medicines;

public sealed class MedicineRegulatoryClassificationTests
{
    [Fact]
    public void Create_SetsSafeRegulatoryDefaults()
    {
        var medicine = Medicine.Create("MED-001", "Dolo 650", "Paracetamol");

        Assert.Equal(ControlledSubstanceType.None, medicine.ControlledDrugClassification);
        Assert.False(medicine.PharmacistValidationRequired);
        Assert.Null(medicine.ApplicableLicenceRequirements);
        Assert.Null(medicine.DispensingRestrictions);
        Assert.Null(medicine.RegulatoryReference);
        Assert.Null(medicine.ClassificationEffectiveDate);
        Assert.Equal(RuleApprovalStatus.Draft, medicine.ClassificationVerificationStatus);
    }

    [Fact]
    public void UpdateRegulatoryClassification_SetsAndTrimsFields()
    {
        var medicine = Medicine.Create("MED-002", "Restyl 0.5", "Alprazolam");
        var effectiveDate = new DateOnly(2026, 12, 25);

        medicine.UpdateRegulatoryClassification(
            controlledDrugClassification: ControlledSubstanceType.NdpsControlled,
            pharmacistValidationRequired: true,
            applicableLicenceRequirements: "  Form 20 / Form 21 + NDPS Register  ",
            dispensingRestrictions: "  Retain duplicate prescription copy for 2 years  ",
            regulatoryReference: "  NDPS Act / Schedule H1  ",
            classificationEffectiveDate: effectiveDate,
            classificationVerificationStatus: RuleApprovalStatus.Verified);

        Assert.Equal(ControlledSubstanceType.NdpsControlled, medicine.ControlledDrugClassification);
        Assert.True(medicine.PharmacistValidationRequired);
        Assert.Equal("Form 20 / Form 21 + NDPS Register", medicine.ApplicableLicenceRequirements);
        Assert.Equal("Retain duplicate prescription copy for 2 years", medicine.DispensingRestrictions);
        Assert.Equal("NDPS Act / Schedule H1", medicine.RegulatoryReference);
        Assert.Equal(effectiveDate, medicine.ClassificationEffectiveDate);
        Assert.Equal(RuleApprovalStatus.Verified, medicine.ClassificationVerificationStatus);
    }

    [Fact]
    public void UpdateProductAttributes_TrimsFieldsAndRejectsNegativeWholesalePrice()
    {
        var medicine = Medicine.Create("MED-003", "Augmentin 625", "Amoxycillin + Clavulanic Acid");
        medicine.UpdateProductAttributes("  625 mg  ", "  Amoxycillin 500mg + Clav 125mg  ", "  Anti-Infective  ", 165.50m);

        Assert.Equal("625 mg", medicine.Strength);
        Assert.Equal("Amoxycillin 500mg + Clav 125mg", medicine.Composition);
        Assert.Equal("Anti-Infective", medicine.Division);
        Assert.Equal(165.50m, medicine.WholesalePrice);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            medicine.UpdateProductAttributes("625 mg", null, null, -0.01m));
    }

    [Fact]
    public void SetProductStatus_SyncsIsActiveAndIsDiscontinuedFlags()
    {
        var medicine = Medicine.Create("MED-004", "Telma 40", "Telmisartan");
        Assert.Equal(ProductStatus.Active, medicine.Status);
        Assert.True(medicine.IsActive);
        Assert.False(medicine.IsDiscontinued);

        medicine.SetProductStatus(ProductStatus.Draft);
        Assert.Equal(ProductStatus.Draft, medicine.Status);
        Assert.False(medicine.IsActive);
        Assert.False(medicine.IsDiscontinued);

        medicine.SetProductStatus(ProductStatus.Blocked);
        Assert.Equal(ProductStatus.Blocked, medicine.Status);
        Assert.False(medicine.IsActive);
        Assert.False(medicine.IsDiscontinued);

        medicine.SetProductStatus(ProductStatus.Discontinued);
        Assert.Equal(ProductStatus.Discontinued, medicine.Status);
        Assert.False(medicine.IsActive);
        Assert.True(medicine.IsDiscontinued);

        medicine.SetProductStatus(ProductStatus.Active);
        Assert.Equal(ProductStatus.Active, medicine.Status);
        Assert.True(medicine.IsActive);
        Assert.False(medicine.IsDiscontinued);
    }
}
