namespace Chandanala.ERP.Application.DocIntel;

public sealed record StoredDocumentInfo(
    string StoragePath,
    string Sha256Hash,
    long FileSizeBytes);

public interface IDocumentStorageService
{
    Task<StoredDocumentInfo> SaveAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken ct = default);

    Task<Stream> OpenReadAsync(string storagePath, CancellationToken ct = default);

    Task DeleteAsync(string storagePath, CancellationToken ct = default);
}
