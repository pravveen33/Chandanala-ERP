using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Compliance.Enums;
namespace Chandanala.ERP.Domain.Medicines.Entities;

public enum ProductStatus
{
    Draft = 0,
    Active = 1,
    Discontinued = 2,
    Blocked = 3
}

public sealed class Medicine : AuditableEntity
{
    private readonly List<MedicineBatch> _batches = new();
    private Medicine()
    {
    }
    public string MedicineCode { get; private set; } = string.Empty;
    public string Barcode { get; private set; } = string.Empty;
    public string BrandName { get; private set; } = string.Empty;
    public string GenericName { get; private set; } = string.Empty;
    public string? Strength { get; private set; }
    public string? Composition { get; private set; }
    public string? Division { get; private set; }
    public decimal? WholesalePrice { get; private set; }
    public ProductStatus Status { get; private set; } = ProductStatus.Active;
    public Guid ManufacturerId { get; private set; }
    public Guid CategoryId { get; private set; }
    public Guid DosageFormId { get; private set; }
    public Guid? RouteOfAdministrationId { get; private set; }
    public Guid? ReleaseTypeId { get; private set; }
    public Guid? PackagingTypeId { get; private set; }
    public Guid PackTypeId { get; private set; }
    public Guid? PackSizeId { get; private set; }
    public Guid UnitOfMeasureId { get; private set; }
    public Guid StorageConditionId { get; private set; }
    public Guid MedicineScheduleId { get; private set; }
    public Guid? RackId { get; private set; }
    public Guid? ShelfId { get; private set; }
    public string? HsnCode { get; private set; }
    public decimal GstPercent { get; private set; }
    public string? Remarks { get; private set; }
    public int MinimumStock { get; private set; }
    public int MaximumStock { get; private set; }
    public int ReorderLevel { get; private set; }
    public bool RequiresPrescription { get; private set; }
    public ControlledSubstanceType ControlledDrugClassification { get; private set; } = ControlledSubstanceType.None;
    public bool PharmacistValidationRequired { get; private set; }
    public string? ApplicableLicenceRequirements { get; private set; }
    public string? DispensingRestrictions { get; private set; }
    public string? RegulatoryReference { get; private set; }
    public DateOnly? ClassificationEffectiveDate { get; private set; }
    public RuleApprovalStatus ClassificationVerificationStatus { get; private set; } = RuleApprovalStatus.Draft;
    public bool IsActive { get; private set; }
    public bool IsDiscontinued { get; private set; }
    public bool AllowRetailSale { get; private set; } = true;
    public bool AllowDistributionSale { get; private set; } = true;
    public IReadOnlyCollection<MedicineBatch> Batches => _batches.AsReadOnly();
    public static Medicine Create(
        string medicineCode,
        string brandName,
        string genericName)
    {
        if (string.IsNullOrWhiteSpace(medicineCode))
            throw new ArgumentException("Medicine code is required.");
        if (string.IsNullOrWhiteSpace(brandName))
            throw new ArgumentException("Brand name is required.");
        if (string.IsNullOrWhiteSpace(genericName))
            throw new ArgumentException("Generic name is required.");
        return new Medicine
        {
            MedicineCode = medicineCode.Trim(),
            BrandName = brandName.Trim(),
            GenericName = genericName.Trim(),
            Status = ProductStatus.Active,
            IsActive = true,
            IsDiscontinued = false,
            AllowRetailSale = true,
            AllowDistributionSale = true
        };
    }
    public void Rename(string brandName)
    {
        if (string.IsNullOrWhiteSpace(brandName))
            throw new ArgumentException(nameof(brandName));
        BrandName = brandName.Trim();
    }
    public void ChangeBarcode(string barcode)
    {
        Barcode = barcode?.Trim() ?? string.Empty;
    }
    public void UpdateClassification(
        Guid manufacturerId,
        Guid categoryId,
        Guid dosageFormId,
        Guid packTypeId,
        Guid? packSizeId,
        Guid unitOfMeasureId,
        Guid storageConditionId,
        Guid medicineScheduleId,
        Guid? rackId = null,
        Guid? shelfId = null,
        Guid? routeOfAdministrationId = null,
        Guid? releaseTypeId = null,
        Guid? packagingTypeId = null)
    {
        ManufacturerId = manufacturerId;
        CategoryId = categoryId;
        DosageFormId = dosageFormId;
        PackTypeId = packTypeId;
        PackSizeId = packSizeId;
        UnitOfMeasureId = unitOfMeasureId;
        StorageConditionId = storageConditionId;
        MedicineScheduleId = medicineScheduleId;
        RackId = rackId;
        ShelfId = shelfId;
        RouteOfAdministrationId = routeOfAdministrationId;
        ReleaseTypeId = releaseTypeId;
        PackagingTypeId = packagingTypeId;
    }
    public void UpdateDetails(
        string genericName,
        string? hsnCode,
        decimal gstPercent,
        string? remarks,
        bool requiresPrescription)
    {
        if (string.IsNullOrWhiteSpace(genericName))
            throw new ArgumentException("Generic name is required.");
        if (gstPercent < 0 || gstPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(gstPercent), "GST % must be between 0 and 100.");
        GenericName = genericName.Trim();
        HsnCode = string.IsNullOrWhiteSpace(hsnCode) ? null : hsnCode.Trim();
        GstPercent = gstPercent;
        Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
        RequiresPrescription = requiresPrescription;
    }
    public void SetStockPolicy(
        int minimum,
        int maximum,
        int reorder)
    {
        if (minimum < 0)
            throw new ArgumentOutOfRangeException(nameof(minimum));
        if (maximum < minimum)
            throw new ArgumentException("Maximum stock cannot be less than minimum stock.");
        if (reorder > maximum)
            throw new ArgumentException("Reorder level cannot exceed maximum stock.");
        MinimumStock = minimum;
        MaximumStock = maximum;
        ReorderLevel = reorder;
    }
    public void AddBatch(MedicineBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (IsDiscontinued)
            throw new InvalidOperationException("Cannot add batches to a discontinued medicine.");
        _batches.Add(batch);
    }
    public void Activate()
    {
        Status = ProductStatus.Active;
        IsActive = true;
        IsDiscontinued = false;
    }
    public void Deactivate()
    {
        Status = ProductStatus.Blocked;
        IsActive = false;
    }
    public void Discontinue()
    {
        Status = ProductStatus.Discontinued;
        IsDiscontinued = true;
        IsActive = false;
    }
    public void SetProductStatus(ProductStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), $"Unsupported product status '{status}'.");
        Status = status;
        switch (status)
        {
            case ProductStatus.Active:
                IsActive = true;
                IsDiscontinued = false;
                break;
            case ProductStatus.Discontinued:
                IsActive = false;
                IsDiscontinued = true;
                break;
            case ProductStatus.Draft:
            case ProductStatus.Blocked:
                IsActive = false;
                IsDiscontinued = false;
                break;
        }
    }
    public void UpdateProductAttributes(
        string? strength,
        string? composition,
        string? division,
        decimal? wholesalePrice)
    {
        if (wholesalePrice is < 0m)
            throw new ArgumentOutOfRangeException(nameof(wholesalePrice), "Wholesale price cannot be negative.");
        Strength = string.IsNullOrWhiteSpace(strength) ? null : strength.Trim();
        Composition = string.IsNullOrWhiteSpace(composition) ? null : composition.Trim();
        Division = string.IsNullOrWhiteSpace(division) ? null : division.Trim();
        WholesalePrice = wholesalePrice;
    }
    public void UpdateRegulatoryClassification(
        ControlledSubstanceType controlledDrugClassification,
        bool pharmacistValidationRequired,
        string? applicableLicenceRequirements,
        string? dispensingRestrictions,
        string? regulatoryReference,
        DateOnly? classificationEffectiveDate,
        RuleApprovalStatus classificationVerificationStatus)
    {
        ControlledDrugClassification = controlledDrugClassification;
        PharmacistValidationRequired = pharmacistValidationRequired;
        ApplicableLicenceRequirements = string.IsNullOrWhiteSpace(applicableLicenceRequirements)
            ? null
            : applicableLicenceRequirements.Trim();
        DispensingRestrictions = string.IsNullOrWhiteSpace(dispensingRestrictions)
            ? null
            : dispensingRestrictions.Trim();
        RegulatoryReference = string.IsNullOrWhiteSpace(regulatoryReference)
            ? null
            : regulatoryReference.Trim();
        ClassificationEffectiveDate = classificationEffectiveDate;
        ClassificationVerificationStatus = classificationVerificationStatus;
    }

    public void UpdateChannels(bool allowRetailSale, bool allowDistributionSale)
    {
        AllowRetailSale = allowRetailSale;
        AllowDistributionSale = allowDistributionSale;
    }

    public bool IsAllowedForChannel(bool isRetail) =>
        isRetail ? AllowRetailSale : AllowDistributionSale;
}
