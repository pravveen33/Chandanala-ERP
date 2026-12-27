using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Domain.DocIntel.Enums;

namespace Chandanala.ERP.Application.Tests.DocIntel;

public sealed class DocumentIngestionServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task IngestAsync_ComputesDeterministicSha256AndPersistsNewDocument()
    {
        var db = new FakeDocIntelDbContext();
        var storage = new FakeDocumentStorageService();
        var service = new DocumentIngestionService(db, storage, new AlwaysEnabledModuleToggleService(), new FixedDocIntelTimeProvider(FixedNow));

        var bytes = Encoding.UTF8.GetBytes("sample-invoice-pdf-bytes");
        var expectedHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        await using var stream = new MemoryStream(bytes);

        var result = await service.IngestAsync(new DocumentIngestionRequest(
            Content: stream,
            OriginalFileName: "bill-001.pdf",
            ContentType: "application/pdf",
            DocumentType: DocumentType.ExpenseBill,
            UploadedBy: "Pharmacist"));

        Assert.False(result.IsDuplicate);
        Assert.Equal(expectedHash, result.Sha256Hash);
        Assert.Equal("DOC-20261225-0001", result.DocumentCode);
        Assert.Equal(1, storage.SaveCalls);
        Assert.Equal(1, db.SaveChangesCalls);
        var saved = Assert.Single(db.Documents);
        Assert.Equal(expectedHash, saved.Sha256Hash);
    }

    [Fact]
    public async Task IngestAsync_RejectsExactDuplicateHashWithoutCallingStorageTwiceOrCreatingSecondRow()
    {
        var db = new FakeDocIntelDbContext();
        var storage = new FakeDocumentStorageService();
        var service = new DocumentIngestionService(db, storage, new AlwaysEnabledModuleToggleService(), new FixedDocIntelTimeProvider(FixedNow));

        var bytes = Encoding.UTF8.GetBytes("identical-bill-bytes");

        await using var firstStream = new MemoryStream(bytes);
        var first = await service.IngestAsync(new DocumentIngestionRequest(
            Content: firstStream,
            OriginalFileName: "bill-001.pdf",
            ContentType: "application/pdf",
            DocumentType: DocumentType.ExpenseBill,
            UploadedBy: "Pharmacist"));

        await using var secondStream = new MemoryStream(bytes);
        var second = await service.IngestAsync(new DocumentIngestionRequest(
            Content: secondStream,
            OriginalFileName: "bill-001-copy.pdf",
            ContentType: "application/pdf",
            DocumentType: DocumentType.ExpenseBill,
            UploadedBy: "Owner"));

        Assert.True(second.IsDuplicate);
        Assert.Equal(first.DocumentId, second.DocumentId);
        Assert.Equal(first.DocumentCode, second.DocumentCode);
        Assert.Equal(first.Sha256Hash, second.Sha256Hash);
        Assert.Equal(1, storage.SaveCalls);
        Assert.Equal(1, db.SaveChangesCalls);
        Assert.Single(db.Documents);
    }

    [Fact]
    public async Task IngestAsync_RejectsUploadExceedingMaxSizeLimit()
    {
        var db = new FakeDocIntelDbContext();
        var storage = new FakeDocumentStorageService();
        var service = new DocumentIngestionService(db, storage, new AlwaysEnabledModuleToggleService(), new FixedDocIntelTimeProvider(FixedNow));

        var oversized = new byte[DocumentIngestionService.DefaultMaxUploadBytes + 1];
        await using var stream = new MemoryStream(oversized);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.IngestAsync(new DocumentIngestionRequest(
                Content: stream,
                OriginalFileName: "huge.pdf",
                ContentType: "application/pdf",
                DocumentType: DocumentType.ExpenseBill,
                UploadedBy: "Pharmacist")));

        Assert.Equal(0, storage.SaveCalls);
        Assert.Empty(db.Documents);
    }

    [Theory]
    [InlineData("application/x-msdownload")]
    [InlineData("text/html")]
    public async Task IngestAsync_RejectsDisallowedContentTypes(string contentType)
    {
        var db = new FakeDocIntelDbContext();
        var storage = new FakeDocumentStorageService();
        var service = new DocumentIngestionService(db, storage, new AlwaysEnabledModuleToggleService(), new FixedDocIntelTimeProvider(FixedNow));

        var bytes = Encoding.UTF8.GetBytes("not-a-document");
        await using var stream = new MemoryStream(bytes);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.IngestAsync(new DocumentIngestionRequest(
                Content: stream,
                OriginalFileName: "payload.bin",
                ContentType: contentType,
                DocumentType: DocumentType.ExpenseBill,
                UploadedBy: "Pharmacist")));

        Assert.Equal(0, storage.SaveCalls);
        Assert.Empty(db.Documents);
    }

    private sealed class AlwaysEnabledModuleToggleService : IModuleToggleService
    {
        public Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.CompletedTask;
        public Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken ct = default)
            => throw new NotSupportedException();
    }
}
