namespace Chandanala.ERP.Application.DocIntel.Models;

public sealed record DistributorManifestRowWarning(
    int RowNumber,
    string Field,
    string Code,
    string Message);

public sealed record DistributorManifestLine(
    int RowNumber,
    string ProductName,
    string? BatchNumber,
    DateOnly? ExpiryDate,
    decimal Quantity,
    decimal FreeQuantity,
    string? PackSize,
    decimal? Mrp,
    decimal? PtrRate,
    decimal? GstPercent,
    string? HsnCode);

public sealed record DistributorManifestProposalPayload(
    string SupplierCode,
    string InvoiceNumber,
    DateOnly InvoiceDate,
    string? TenantId,
    string ContentSha256,
    int TotalRows,
    int ValidLineCount,
    IReadOnlyList<DistributorManifestLine> Lines,
    IReadOnlyList<DistributorManifestRowWarning> Warnings);
