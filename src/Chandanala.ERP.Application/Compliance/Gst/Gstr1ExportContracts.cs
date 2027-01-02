namespace Chandanala.ERP.Application.Compliance.Gst;

public enum Gstr1ExportFormat
{
    Csv = 1,
    Json = 2
}

public sealed record Gstr1PeriodRequest(
    int Year,
    int Month);

public sealed record Gstr1Table4B2BRow(
    string InvoiceNumber,
    DateOnly InvoiceDate,
    string CustomerGstin,
    string PlaceOfSupply,
    bool IsInterState,
    decimal TaxableValue,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal CessAmount,
    decimal InvoiceValue);

public sealed record Gstr1Table7B2CSmallRow(
    string Channel,
    string PlaceOfSupply,
    decimal GstRate,
    decimal TaxableValue,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal CessAmount);

public sealed record Gstr1Table12HsnRow(
    string HsnCode,
    string Uqc,
    decimal GstRate,
    decimal TotalQuantity,
    decimal TaxableValue,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal CessAmount,
    decimal TotalValue);

public sealed record Gstr1Table13DocIssuedRow(
    string DocumentType,
    string SerialFrom,
    string SerialTo,
    int TotalIssued,
    int CancelledCount,
    int NetIssued);

public sealed record Gstr1ReturnSnapshot(
    int Year,
    int Month,
    IReadOnlyList<Gstr1Table4B2BRow> Table4B2B,
    IReadOnlyList<Gstr1Table7B2CSmallRow> Table7B2CSmall,
    IReadOnlyList<Gstr1Table12HsnRow> Table12Hsn,
    IReadOnlyList<Gstr1Table13DocIssuedRow> Table13DocumentsIssued);

public sealed record Gstr1ExportArtifact(
    string FileName,
    string ContentType,
    byte[] Content);

/// <summary>
/// Strictly read-only query boundary for GSTR-1 Tables 4, 7, 12, and 13.
/// </summary>
public interface IGstr1ReportService
{
    Task<Gstr1ReturnSnapshot> GetReturnSnapshotAsync(
        Gstr1PeriodRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Deterministic, BOM-free UTF-8 exporter for GSTR-1 Tables 4, 7, 12, and 13.
/// </summary>
public interface IGstr1Exporter
{
    Gstr1ExportArtifact ExportTable4B2B(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format);

    Gstr1ExportArtifact ExportTable7B2CSmall(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format);

    Gstr1ExportArtifact ExportTable12Hsn(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format);

    Gstr1ExportArtifact ExportTable13DocumentsIssued(Gstr1ReturnSnapshot snapshot, Gstr1ExportFormat format);
}
