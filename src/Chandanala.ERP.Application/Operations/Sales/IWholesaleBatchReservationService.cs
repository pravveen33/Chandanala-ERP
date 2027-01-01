namespace Chandanala.ERP.Application.Operations.Sales;

public static class WholesaleBatchReservationBlockReasons
{
    public const string TenantRequired = "TENANT_REQUIRED";
    public const string InvalidReservationRequest = "INVALID_RESERVATION_REQUEST";
    public const string BatchReservationConflict = "BATCH_RESERVATION_CONFLICT";
}

public sealed record ReserveBatchRequest(
    Guid TenantId,
    Guid BatchId,
    int Quantity,
    string ReferenceType,
    string ReferenceId,
    DateTime ExpiresAtUtc,
    Guid? LocationId = null);

public sealed record ReserveBatchResult(
    bool Succeeded,
    Guid? ReservationId,
    Guid BatchId,
    int RequestedQuantity,
    int AffectedRows,
    string? BlockingReason);

public interface IWholesaleBatchReservationService
{
    Task<ReserveBatchResult> ReserveAtomicallyAsync(
        ReserveBatchRequest request,
        CancellationToken ct = default);
}
