using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Web.Services.DocIntel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Chandanala.ERP.Web.Tests.DocIntel;

public sealed class DocIntelIntakeTests
{
    [Theory]
    [InlineData("invoice.pdf", "application/pdf", 1024, "application/pdf")]
    [InlineData("photo.jpg", "image/jpeg", 2048, "image/jpeg")]
    [InlineData("photo.jpeg", "image/jpeg", 2048, "image/jpeg")]
    [InlineData("scan.png", "image/png", 4096, "image/png")]
    [InlineData("scan.webp", "image/webp", 4096, "image/webp")]
    [InlineData("fax.tif", "image/tiff", 4096, "image/tiff")]
    [InlineData("fax.tiff", null, 4096, "image/tiff")]
    [InlineData("camera.jpg", "application/octet-stream", 512, "image/jpeg")]
    public void Validator_AllowsValidExtensionsAndMimeTypes(
        string fileName,
        string? mimeType,
        long sizeBytes,
        string expectedMime)
    {
        var result = DocIntelFileValidator.Validate(fileName, mimeType, sizeBytes);

        Assert.True(result.IsValid);
        Assert.Null(result.ErrorCode);
        Assert.Equal(expectedMime, result.ResolvedContentType);
    }

    [Theory]
    [InlineData("script.exe", "application/octet-stream", 100, "unsupported_extension")]
    [InlineData("macro.docm", "application/vnd.ms-word", 100, "unsupported_extension")]
    [InlineData("noext", "image/png", 100, "unsupported_extension")]
    [InlineData("invoice.pdf", "text/html", 100, "unsupported_mime_type")]
    [InlineData("empty.pdf", "application/pdf", 0, "empty_file")]
    [InlineData("huge.pdf", "application/pdf", DocIntelFileValidator.MaxUploadBytes + 1, "file_too_large")]
    [InlineData("", "application/pdf", 100, "empty_filename")]
    public void Validator_RejectsInvalidFiles(
        string fileName,
        string? mimeType,
        long sizeBytes,
        string expectedErrorCode)
    {
        var result = DocIntelFileValidator.Validate(fileName, mimeType, sizeBytes);

        Assert.False(result.IsValid);
        Assert.Equal(expectedErrorCode, result.ErrorCode);
    }

    [Fact]
    public async Task ScanInboxProcessor_IngestsValidFile_RejectsDisallowed_AndSkipsLocked()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"docintel-inbox-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var validPath = Path.Combine(tempDir, "bill-001.pdf");
            var invalidPath = Path.Combine(tempDir, "notes.txt");
            var lockedPath = Path.Combine(tempDir, "scanning.png");

            await File.WriteAllBytesAsync(validPath, [0x25, 0x50, 0x44, 0x46]);
            await File.WriteAllBytesAsync(invalidPath, [0x41, 0x42, 0x43]);
            await File.WriteAllBytesAsync(lockedPath, [0x89, 0x50, 0x4E, 0x47]);

            var fakeIngestion = new FakeDocumentIngestionService();
            var services = new ServiceCollection();
            services.AddScoped<IDocumentIngestionService>(_ => fakeIngestion);
            await using var provider = services.BuildServiceProvider();

            var processor = new ScanInboxProcessor(
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<ScanInboxProcessor>.Instance);

            ScanInboxBatchResult result;
            using (var lockHandle = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                result = await processor.ProcessOnceAsync(tempDir, defaultTenantId: null, CancellationToken.None);
            }

            Assert.Equal(1, result.IngestedCount);
            Assert.Equal(0, result.DuplicateCount);
            Assert.Equal(1, result.RejectedCount);
            Assert.Equal(1, result.SkippedLockedCount);
            Assert.Single(fakeIngestion.Requests);
            Assert.Equal("bill-001.pdf", fakeIngestion.Requests[0].OriginalFileName);
            Assert.Equal("ScanInboxFolder", fakeIngestion.Requests[0].SourceChannel);
            Assert.True(File.Exists(Path.Combine(tempDir, "processed", "bill-001.pdf")));
            Assert.True(File.Exists(Path.Combine(tempDir, "rejected", "notes.txt")));
            Assert.True(File.Exists(lockedPath));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private sealed class FakeDocumentIngestionService : IDocumentIngestionService
    {
        public List<DocumentIngestionRequest> Requests { get; } = [];

        public Task<DocumentIngestionResult> IngestAsync(DocumentIngestionRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            return Task.FromResult(new DocumentIngestionResult(
                IsDuplicate: false,
                DocumentId: Guid.NewGuid(),
                DocumentCode: "DOC-TEST-0001",
                Sha256Hash: "0123456789abcdef0123456789abcdef",
                StoragePath: "test/bill-001.pdf",
                Message: null));
        }
    }
}
