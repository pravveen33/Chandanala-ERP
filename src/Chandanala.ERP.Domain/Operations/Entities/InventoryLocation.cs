using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public enum InventoryLocationType
{
    Company = 1,
    Branch = 2,
    Store = 3,
    Godown = 4,
    Rack = 5,
    Shelf = 6,
    Bin = 7
}

public sealed class InventoryLocation : AuditableEntity
{
    private InventoryLocation()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public InventoryLocationType LocationType { get; private set; }

    public Guid? ParentLocationId { get; private set; }

    public bool IsRetailSellable { get; private set; }

    public bool IsActive { get; private set; } = true;

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static InventoryLocation Create(
        string code,
        string name,
        InventoryLocationType locationType,
        bool isRetailSellable,
        Guid? parentLocationId = null,
        bool isActive = true,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Location code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Location name is required.", nameof(name));

        if (!Enum.IsDefined(locationType))
            throw new ArgumentOutOfRangeException(nameof(locationType), locationType, "Unsupported inventory location type.");

        if (parentLocationId == Guid.Empty)
            throw new ArgumentException("ParentLocationId cannot be Guid.Empty.", nameof(parentLocationId));

        return new InventoryLocation
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            LocationType = locationType,
            ParentLocationId = parentLocationId,
            IsRetailSellable = isRetailSellable,
            IsActive = isActive
        };
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Location name is required.", nameof(name));

        Name = name.Trim();
    }

    public void SetRetailSellable(bool isRetailSellable) => IsRetailSellable = isRetailSellable;

    public void SetActive(bool isActive) => IsActive = isActive;
}
