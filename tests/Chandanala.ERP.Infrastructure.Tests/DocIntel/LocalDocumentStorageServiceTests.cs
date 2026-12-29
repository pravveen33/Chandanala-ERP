using System.Text;
using Chandanala.ERP.Infrastructure.DocIntel;

namespace Chandanala.ERP.Infrastructure.Tests.DocIntel;

public sealed class LocalDocumentStorageServiceTests
{
    [Fact]
    public async Task SaveOpenDelete_RoundTrip_StoresDeterministicallyOutsideOriginalFileName()
    {
        var root = CreateTempRoot();
        try
        {
            var service = new LocalDocumentStorageService(root);
            var payload = Encoding.UTF8.GetBytes("%PDF-1.4 sample invoice payload");
            await using var ms = new MemoryStream(payload);

            var info = await service.SaveAsync(ms, "../../../../evil-invoice.PDF", "application/pdf");

            Assert.EndsWith(".pdf", info.StoragePath);
            Assert.DoesNotContain("evil-invoice", info.StoragePath, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("..", info.StoragePath);
            Assert.Equal(payload.LongLength, info.FileSizeBytes);
            Assert.Equal(64, info.Sha256Hash.Length);

            await using (var readStream = await service.OpenReadAsync(info.StoragePath))
            {
                using var copy = new MemoryStream();
                await readStream.CopyToAsync(copy);
                Assert.Equal(payload, copy.ToArray());
            }

            await service.DeleteAsync(info.StoragePath);
            await Assert.ThrowsAsync<FileNotFoundException>(() => service.OpenReadAsync(info.StoragePath));
        }
        finally
        {
            DeleteTempRoot(root);
        }
    }

    [Fact]
    public async Task SaveAsync_IdenticalContent_DeduplicatesBySha256()
    {
        var root = CreateTempRoot();
        try
        {
            var service = new LocalDocumentStorageService(root);
            var payload = Encoding.UTF8.GetBytes("duplicate-scan-bytes");

            await using var s1 = new MemoryStream(payload);
            await using var s2 = new MemoryStream(payload);

            var first = await service.SaveAsync(s1, "scan1.jpg", "image/jpeg");
            var second = await service.SaveAsync(s2, "different-name.jpg", "image/jpeg");

            Assert.Equal(first.Sha256Hash, second.Sha256Hash);
            Assert.Equal(first.StoragePath, second.StoragePath);
        }
        finally
        {
            DeleteTempRoot(root);
        }
    }

    [Theory]
    [InlineData("malware.exe")]
    [InlineData("sheet.csv")]
    [InlineData("script.js")]
    [InlineData("noextension")]
    public async Task SaveAsync_DisallowedExtension_ThrowsInvalidOperationException(string fileName)
    {
        var root = CreateTempRoot();
        try
        {
            var service = new LocalDocumentStorageService(root);
            await using var ms = new MemoryStream([1, 2, 3]);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SaveAsync(ms, fileName, "application/octet-stream"));
        }
        finally
        {
            DeleteTempRoot(root);
        }
    }

    [Fact]
    public async Task SaveAsync_Exceeding15Mb_ThrowsInvalidOperationException()
    {
        var root = CreateTempRoot();
        try
        {
            var service = new LocalDocumentStorageService(root);
            var oversized = new byte[LocalDocumentStorageService.MaxFileSizeBytes + 1];
            await using var ms = new MemoryStream(oversized);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SaveAsync(ms, "huge-scan.tiff", "image/tiff"));
        }
        finally
        {
            DeleteTempRoot(root);
        }
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("../../secret.pdf")]
    [InlineData("/etc/passwd")]
    [InlineData("..\\..\\secret.pdf")]
    [InlineData("C:\\Windows\\System32\\cmd.exe")]
    public async Task OpenReadAsync_PathTraversal_ThrowsInvalidOperationException(string maliciousPath)
    {
        var root = CreateTempRoot();
        try
        {
            var service = new LocalDocumentStorageService(root);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.OpenReadAsync(maliciousPath));
        }
        finally
        {
            DeleteTempRoot(root);
        }
    }

    private static string CreateTempRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), $"docintel-store-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteTempRoot(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }
}
