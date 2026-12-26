namespace Chandanala.ERP.Application.Finance.Notes;

public interface INotePostingService
{
    Task<PostNoteResult> PostCreditNoteAsync(
        PostCreditNoteRequest request,
        CancellationToken ct = default);

    Task<PostNoteResult> PostDebitNoteAsync(
        PostDebitNoteRequest request,
        CancellationToken ct = default);
}
