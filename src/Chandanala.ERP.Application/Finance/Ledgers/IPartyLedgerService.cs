namespace Chandanala.ERP.Application.Finance.Ledgers;

public interface IPartyLedgerService
{
    Task<PartyLedgerStatementDto> GetCustomerLedgerAsync(
        Guid customerId,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default);

    Task<PartyLedgerStatementDto> GetSupplierLedgerAsync(
        Guid supplierId,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default);

    Task<ControlAccountReconciliationDto> ReconcileControlAccountAsync(
        string controlAccountCode,
        CancellationToken ct = default);
}
