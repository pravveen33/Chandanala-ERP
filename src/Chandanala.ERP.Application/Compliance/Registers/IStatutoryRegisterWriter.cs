namespace Chandanala.ERP.Application.Compliance.Registers;

/// <summary>
/// Append-only writer for statutory compliance registers (Schedule H1, Schedule X, and NDPS audit events).
/// </summary>
public interface IStatutoryRegisterWriter
{
    Task<RecordDispenseComplianceResult> RecordDispenseAsync(
        RecordDispenseComplianceRequest request,
        CancellationToken ct = default);
}
