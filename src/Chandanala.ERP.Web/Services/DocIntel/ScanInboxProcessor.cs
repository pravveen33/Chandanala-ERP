using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Infrastructure.Persistence.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Web.Services.DocIntel;

public sealed record ScanInboxBatchResult(
    int IngestedCount,
    int DuplicateCount,
    int RejectedCount,
    int SkippedLockedCount);

/// <summary>
/// Safely ingests scanner-dropped files from a watch folder without partial-read locks.
/// Accepted files are moved to <c>processing/</c>, ingested via <see cref="IDocumentIngestionService"/>,
/// and then moved to <c>processed/</c> (or <c>rejected/</c> on validation/ingestion failure).
/// </summary>
public sealed class ScanInboxProcessor
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScanInboxProcessor> _logger;

    public ScanInboxProcessor(
        IServiceScopeFactory scopeFactory,
        ILogger<ScanInboxProcessor> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScanInboxBatchResult> ProcessOnceAsync(
        string inboxPath,
        Guid? defaultTenantId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(inboxPath) || !Directory.Exists(inboxPath))
        {
            return new ScanInboxBatchResult(0, 0, 0, 0);
        }

        var processingDir = Path.Combine(inboxPath, "processing");
        var processedDir = Path.Combine(inboxPath, "processed");
        var rejectedDir = Path.Combine(inboxPath, "rejected");

        var ingested = 0;
        var duplicates = 0;
        var rejected = 0;
        var skippedLocked = 0;

        foreach (var sourcePath in Directory.EnumerateFiles(inboxPath))
        {
            ct.ThrowIfCancellationRequested();

            if (!IsFileReadyForExclusiveRead(sourcePath))
            {
                skippedLocked++;
                continue;
            }

            var fileName = Path.GetFileName(sourcePath);
            var fileInfo = new FileInfo(sourcePath);
            var validation = DocIntelFileValidator.Validate(fileName, null, fileInfo.Length);
            if (!validation.IsValid)
            {
                MoveWithUniqueName(sourcePath, rejectedDir, fileName);
                rejected++;
                _logger.LogWarning(
                    "Scan inbox rejected '{FileName}': {Reason}",
                    fileName,
                    validation.ErrorMessage);
                continue;
            }

            var processingPath = MoveWithUniqueName(sourcePath, processingDir, fileName);
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var tenantContext = scope.ServiceProvider.GetService<TenantContext>();
                if (tenantContext is not null)
                {
                    if (defaultTenantId.HasValue && defaultTenantId.Value != Guid.Empty)
                    {
                        tenantContext.SetTenant(defaultTenantId.Value);
                    }
                    else
                    {
                        tenantContext.Clear();
                    }
                }

                var ingestionService = scope.ServiceProvider.GetRequiredService<IDocumentIngestionService>();
                await using var stream = new FileStream(
                    processingPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read);

                var result = await ingestionService.IngestAsync(new DocumentIngestionRequest(
                    Content: stream,
                    OriginalFileName: fileName,
                    ContentType: validation.ResolvedContentType,
                    DocumentType: DocumentType.PurchaseInvoice,
                    UploadedBy: "scan-inbox-watcher",
                    SourceChannel: "ScanInboxFolder"),
                    ct).ConfigureAwait(false);

                stream.Close();
                MoveWithUniqueName(processingPath, processedDir, fileName);

                if (result.IsDuplicate)
                {
                    duplicates++;
                }
                else
                {
                    ingested++;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Scan inbox failed to ingest '{FileName}'; moving to rejected.", fileName);
                if (File.Exists(processingPath))
                {
                    MoveWithUniqueName(processingPath, rejectedDir, fileName);
                }

                rejected++;
            }
        }

        return new ScanInboxBatchResult(ingested, duplicates, rejected, skippedLocked);
    }

    public static bool IsFileReadyForExclusiveRead(string path)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string MoveWithUniqueName(string sourcePath, string targetDirectory, string originalFileName)
    {
        Directory.CreateDirectory(targetDirectory);
        var destination = Path.Combine(targetDirectory, originalFileName);
        if (File.Exists(destination))
        {
            var stem = Path.GetFileNameWithoutExtension(originalFileName);
            var ext = Path.GetExtension(originalFileName);
            destination = Path.Combine(targetDirectory, $"{stem}_{Guid.NewGuid():N}{ext}");
        }

        File.Move(sourcePath, destination);
        return destination;
    }
}
