using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class FinancialCommitment : AuditableEntity
{
    private FinancialCommitment()
    {
    }

    public string CommitmentCode { get; private set; } = string.Empty;

    public CommitmentType CommitmentType { get; private set; }

    public OwnershipScope OwnershipScope { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? ReferenceNumber { get; private set; }

    public string? ContactName { get; private set; }

    public string? ContactPhone { get; private set; }

    public string? Address { get; private set; }

    public decimal TotalValue { get; private set; }

    public decimal InstalmentAmount { get; private set; }

    public int? TotalInstalments { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public DateOnly? MaturityDate { get; private set; }

    public decimal? ExpectedSettlement { get; private set; }

    public decimal? ActualSettlement { get; private set; }

    public Guid LinkedAccountId { get; private set; }

    public CommitmentStatus Status { get; private set; } = CommitmentStatus.Active;

    public string? Remarks { get; private set; }

    public static FinancialCommitment Create(
        string commitmentCode,
        CommitmentType commitmentType,
        OwnershipScope ownershipScope,
        string name,
        decimal totalValue,
        decimal instalmentAmount,
        DateOnly startDate,
        Guid linkedAccountId,
        string? referenceNumber = null,
        string? contactName = null,
        string? contactPhone = null,
        string? address = null,
        int? totalInstalments = null,
        DateOnly? endDate = null,
        DateOnly? maturityDate = null,
        decimal? expectedSettlement = null,
        decimal? actualSettlement = null,
        string? remarks = null)
    {
        if (string.IsNullOrWhiteSpace(commitmentCode))
            throw new ArgumentException("CommitmentCode is required.", nameof(commitmentCode));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        if (linkedAccountId == Guid.Empty)
            throw new ArgumentException("LinkedAccountId is required.", nameof(linkedAccountId));

        if (totalValue < 0m)
            throw new ArgumentOutOfRangeException(nameof(totalValue), "TotalValue cannot be negative.");

        if (instalmentAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(instalmentAmount), "InstalmentAmount cannot be negative.");

        if (totalInstalments is < 1)
            throw new ArgumentOutOfRangeException(nameof(totalInstalments), "TotalInstalments must be at least 1.");

        if (endDate.HasValue && endDate.Value < startDate)
            throw new ArgumentException("EndDate cannot be earlier than StartDate.", nameof(endDate));

        if (maturityDate.HasValue && maturityDate.Value < startDate)
            throw new ArgumentException("MaturityDate cannot be earlier than StartDate.", nameof(maturityDate));

        return new FinancialCommitment
        {
            CommitmentCode = commitmentCode.Trim(),
            CommitmentType = commitmentType,
            OwnershipScope = ownershipScope,
            Name = name.Trim(),
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim(),
            ContactName = string.IsNullOrWhiteSpace(contactName) ? null : contactName.Trim(),
            ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim(),
            Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim(),
            TotalValue = totalValue,
            InstalmentAmount = instalmentAmount,
            TotalInstalments = totalInstalments,
            StartDate = startDate,
            EndDate = endDate,
            MaturityDate = maturityDate,
            ExpectedSettlement = expectedSettlement,
            ActualSettlement = actualSettlement,
            LinkedAccountId = linkedAccountId,
            Status = CommitmentStatus.Active,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };
    }
}
