using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.MedicineCategories.Entities;

public sealed class MedicineCategory : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int DisplayOrder { get; private set; }

    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }

    private MedicineCategory()
    {
        // Required by EF Core
    }

    public MedicineCategory(
        string code,
        string name,
        string? description,
        int displayOrder = 0)
    {
        SetCode(code);
        Rename(name);
        UpdateDescription(description);

        DisplayOrder = displayOrder;
        IsActive = true;
        IsDeleted = false;

        CreatedUtc = DateTime.UtcNow;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Category name is required.", nameof(name));

        Name = name.Trim();
        LastModifiedUtc = DateTime.UtcNow;
    }

    public void SetCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Category code is required.", nameof(code));

        Code = code.Trim().ToUpperInvariant();
        LastModifiedUtc = DateTime.UtcNow;
    }

    public void UpdateDescription(string? description)
    {
        Description = string.IsNullOrWhiteSpace(description)
            ? null
            : description.Trim();

        LastModifiedUtc = DateTime.UtcNow;
    }

    public void ChangeDisplayOrder(int displayOrder)
    {
        DisplayOrder = displayOrder;
        LastModifiedUtc = DateTime.UtcNow;
    }

    public void Activate()
    {
        IsActive = true;
        LastModifiedUtc = DateTime.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        LastModifiedUtc = DateTime.UtcNow;
    }

    public void SoftDelete()
    {
        IsDeleted = true;
        IsActive = false;
        LastModifiedUtc = DateTime.UtcNow;
    }
}
