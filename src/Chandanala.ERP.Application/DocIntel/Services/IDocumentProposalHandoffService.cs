namespace Chandanala.ERP.Application.DocIntel.Services;

public interface IDocumentProposalHandoffService
{
    Task<ExpenseProposalHandoffResult> HandOffExpenseProposalAsync(
        Guid proposalId,
        string handedOffBy,
        CancellationToken ct = default);
}

public sealed record ExpenseProposalHandoffResult(
    Guid ProposalId,
    Guid ExpenseEntryId,
    string ExpenseNumber,
    decimal TotalAmount);
