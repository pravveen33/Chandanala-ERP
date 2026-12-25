using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.DocIntel.Models;

public sealed record CommitmentProposalPayload(
    ExtractedField<string?> OrganisationName,
    ExtractedField<CommitmentType?> CommitmentTypeCandidate,
    ExtractedField<OwnershipScope?> OwnershipScopeCandidate,
    ExtractedField<string?> ReceiptNumber,
    ExtractedField<string?> AccountOrMemberNumber,
    ExtractedField<string?> PaymentPeriod,
    ExtractedField<int?> InstalmentNumber,
    ExtractedField<decimal?> AmountDue,
    ExtractedField<decimal?> AmountPaid,
    ExtractedField<DateOnly?> PaymentDate,
    ExtractedField<string?> TransactionRef,
    bool RequiresManualScopeCheck);
