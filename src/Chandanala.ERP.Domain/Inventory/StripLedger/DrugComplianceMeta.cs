namespace ChandanalaCore.Inventory;

/// <summary>
/// Immutable historical snapshot of drug compliance metadata captured at transaction time.
/// Updating catalog CIMS/MIMS/HSN/schedule values creates a new record and never mutates past invoices or ledger entries.
/// </summary>
public sealed record DrugComplianceMeta(
    string HsnCode,
    string ScheduleCategory,
    string StorageType,
    bool RequiresPrescription,
    string IndexSource)
{
    public static DrugComplianceMeta Create(
        string hsnCode,
        string scheduleCategory,
        string storageType,
        bool requiresPrescription,
        string indexSource)
    {
        if (string.IsNullOrWhiteSpace(hsnCode))
            throw new ArgumentException("HsnCode is required.", nameof(hsnCode));
        if (string.IsNullOrWhiteSpace(scheduleCategory))
            throw new ArgumentException("ScheduleCategory is required.", nameof(scheduleCategory));
        if (string.IsNullOrWhiteSpace(storageType))
            throw new ArgumentException("StorageType is required.", nameof(storageType));
        if (string.IsNullOrWhiteSpace(indexSource))
            throw new ArgumentException("IndexSource is required.", nameof(indexSource));

        return new(
            HsnCode: hsnCode.Trim(),
            ScheduleCategory: scheduleCategory.Trim(),
            StorageType: storageType.Trim(),
            RequiresPrescription: requiresPrescription,
            IndexSource: indexSource.Trim());
    }

    public DrugComplianceMeta CreateSnapshot() => this with { };

    public DrugComplianceMeta Snapshot() => CreateSnapshot();
}
