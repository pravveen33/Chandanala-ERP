using System.Security.Cryptography;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.DocIntel.Services;

public sealed class DocumentIngestionService : IDocumentIngestionService
{
    public const long DefaultMaxUploadBytes = 15L * 1024 * 1024;
    private const int CopyBufferSize = 81920;

    public static readonly IReadOnlySet<string> AllowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/tiff"
    };

    private readonly IDocIntelDbContext _docIntelDb;
    private readonly IDocumentStorageService _storageService;
    private readonly IModuleToggleService _moduleToggleService;
    private readonly TimeProvider _timeProvider;
    private readonly long _maxUploadBytes;

    public DocumentIngestionService(
        IDocIntelDbContext docIntelDb,
        IDocumentStorageService storageService,
        IModuleToggleService moduleToggleService,
        TimeProvider timeProvider,
        long maxUploadBytes = DefaultMaxUploadBytes)
    {
        _docIntelDb = docIntelDb ?? throw new ArgumentNullException(nameof(docIntelDb));
        _storageService = storageService ?? throw new ArgumentNullException(nameof(storageService));
        _moduleToggleService = moduleToggleService ?? throw new ArgumentNullException(nameof(moduleToggleService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        if (maxUploadBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxUploadBytes), "maxUploadBytes must be greater than zero.");

        _maxUploadBytes = maxUploadBytes;
    }

    public async Task<DocumentIngestionResult> IngestAsync(DocumentIngestionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.D9OptionalAI, ct);
        await _moduleToggleService.EnsureEnabledAsync(ModuleToggleCatalog.DocIntel, ct);
        ArgumentNullException.ThrowIfNull(request.Content);

        if (string.IsNullOrWhiteSpace(request.OriginalFileName))
            throw new ArgumentException("OriginalFileName is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.ContentType))
            throw new ArgumentException("ContentType is required.", nameof(request));

        var normalizedContentType = request.ContentType.Split(';', 2)[0].Trim();
        if (!AllowedContentTypes.Contains(normalizedContentType))
            throw new ArgumentException($"Unsupported content type '{normalizedContentType}'.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.UploadedBy))
            throw new ArgumentException("UploadedBy is required.", nameof(request));

        if (request.Content.CanSeek)
        {
            if (request.Content.Length > _maxUploadBytes)
                throw new InvalidOperationException($"Uploaded document exceeds the maximum allowed size of {_maxUploadBytes} bytes.");

            request.Content.Position = 0;
        }

        await using var buffer = new MemoryStream();
        var chunk = new byte[CopyBufferSize];
        long totalRead = 0;
        int bytesRead;
        while ((bytesRead = await request.Content.ReadAsync(chunk, ct)) > 0)
        {
            totalRead += bytesRead;
            if (totalRead > _maxUploadBytes)
                throw new InvalidOperationException($"Uploaded document exceeds the maximum allowed size of {_maxUploadBytes} bytes.");

            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), ct);
        }

        if (buffer.Length == 0)
        {
            throw new InvalidOperationException("Uploaded document stream is empty.");
        }

        var bytes = buffer.ToArray();
        var sha256Hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        var existing = await _docIntelDb.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Sha256Hash == sha256Hash, ct);

        if (existing is not null)
        {
            return new DocumentIngestionResult(
                IsDuplicate: true,
                DocumentId: existing.Id,
                DocumentCode: existing.DocumentCode,
                Sha256Hash: existing.Sha256Hash,
                StoragePath: existing.StoragePath,
                Message: $"Duplicate document already exists as '{existing.DocumentCode}'.");
        }

        buffer.Position = 0;
        var stored = await _storageService.SaveAsync(
            buffer,
            request.OriginalFileName,
            request.ContentType,
            ct);

        var now = _timeProvider.GetUtcNow();
        var documentCode = await GenerateNextDocumentCodeAsync(now, ct);

        var document = DocIntelDocument.Create(
            documentCode: documentCode,
            documentType: request.DocumentType,
            originalFileName: request.OriginalFileName,
            contentType: request.ContentType,
            fileSizeBytes: stored.FileSizeBytes > 0 ? stored.FileSizeBytes : bytes.LongLength,
            storagePath: stored.StoragePath,
            sha256Hash: sha256Hash,
            uploadedBy: request.UploadedBy,
            uploadedAt: now,
            businessDuplicateKey: request.BusinessDuplicateKey,
            sourceChannel: request.SourceChannel,
            remarks: request.Remarks);

        _docIntelDb.Documents.Add(document);
        await _docIntelDb.SaveChangesAsync(ct);

        return new DocumentIngestionResult(
            IsDuplicate: false,
            DocumentId: document.Id,
            DocumentCode: document.DocumentCode,
            Sha256Hash: document.Sha256Hash,
            StoragePath: document.StoragePath,
            Message: null);
    }

    private async Task<string> GenerateNextDocumentCodeAsync(DateTimeOffset now, CancellationToken ct)
    {
        var prefix = $"DOC-{now:yyyyMMdd}-";
        var existingCodes = await _docIntelDb.Documents
            .AsNoTracking()
            .Where(d => d.DocumentCode.StartsWith(prefix))
            .Select(d => d.DocumentCode)
            .ToListAsync(ct);

        var maxSeq = 0;
        foreach (var code in existingCodes)
        {
            if (code.Length > prefix.Length && int.TryParse(code[prefix.Length..], out var seq) && seq > maxSeq)
            {
                maxSeq = seq;
            }
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }
}
