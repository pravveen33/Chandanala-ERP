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
}
