using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.Finance.Notes;

public sealed record PostCreditNoteRequest(
    Guid CreditNoteId,
    string PostedBy,
    string? ContraAccountCode = null,
    string? GstAccountCode = null,
    string? Narration = null);

public sealed record PostDebitNoteRequest(
    Guid DebitNoteId,
    string PostedBy,
    string? ContraAccountCode = null,
    string? GstAccountCode = null,
    string? Narration = null);

public sealed record PostNoteResult(
    Guid NoteId,
    string NoteNumber,
    Guid JournalEntryId,
    decimal TotalAmount,
    NoteDocumentCategory DocumentCategory,
    NoteWorkflowStatus Status);
