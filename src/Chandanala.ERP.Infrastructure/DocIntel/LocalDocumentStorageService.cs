using System.Security.Cryptography;
using Chandanala.ERP.Application.DocIntel;
using Microsoft.Extensions.Configuration;

namespace Chandanala.ERP.Infrastructure.DocIntel;

/// <summary>
/// Safe local filesystem implementation of <see cref="IDocumentStorageService"/>.
/// Stores uploaded scans, PDFs, and camera photos outside <c>wwwroot</c> using deterministic
/// SHA-256 filenames, strict extension allowlisting, 15 MB size cap, and path-traversal protection.
/// </summary>
public sealed class LocalDocumentStorageService : IDocumentStorageService
{
    public const long MaxFileSizeBytes = 15L * 1024 * 1024;

    public static readonly IReadOnlySet<string> AllowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf",
        ".jpg",
        ".jpeg",
        ".png",
        ".webp",
        ".tif",
        ".tiff"
    };

    private readonly string _rootDirectory;

    public LocalDocumentStorageService(IConfiguration configuration)
        : this(ResolveRootPath(configuration))
    {
    }

    public LocalDocumentStorageService(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
            throw new ArgumentException("Storage root directory is required.", nameof(rootDirectory));

        _rootDirectory = Path.GetFullPath(rootDirectory.Trim());
        Directory.CreateDirectory(_rootDirectory);
    }

    public async Task<StoredDocumentInfo> SaveAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (string.IsNullOrWhiteSpace(originalFileName))
            throw new ArgumentException("OriginalFileName is required.", nameof(originalFileName));

        // Extract only the extension from the untrusted filename; never use the name itself on disk.
        var ext = Path.GetExtension(originalFileName.Trim()).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
            throw new InvalidOperationException($"Unsupported file extension '{ext}'. Allowed: {string.Join(", ", AllowedExtensions.Order())}.");

        if (content.CanSeek)
        {
            if (content.Length > MaxFileSizeBytes)
                throw new InvalidOperationException($"File exceeds maximum allowed size of {MaxFileSizeBytes / (1024 * 1024)} MB.");

            content.Position = 0;
        }

        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long totalRead = 0;
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(chunk, ct)) > 0)
        {
            totalRead += bytesRead;
            if (totalRead > MaxFileSizeBytes)
                throw new InvalidOperationException($"File exceeds maximum allowed size of {MaxFileSizeBytes / (1024 * 1024)} MB.");

            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), ct);
        }

        if (buffer.Length == 0)
            throw new InvalidOperationException("Uploaded document stream is empty.");

        var bytes = buffer.ToArray();
        var sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var relativePath = Path.Combine(sha256[..2], $"{sha256}{ext}");
        var fullPath = ResolveSafeFullPath(relativePath);

        // Idempotent SHA-256 deduplication: do not overwrite existing identical blob.
        if (!File.Exists(fullPath))
        {
            var dir = Path.GetDirectoryName(fullPath)!;
            Directory.CreateDirectory(dir);
            await File.WriteAllBytesAsync(fullPath, bytes, ct);
        }

        return new StoredDocumentInfo(
            StoragePath: relativePath.Replace('\\', '/'),
            Sha256Hash: sha256,
            FileSizeBytes: bytes.LongLength);
    }

    public Task<Stream> OpenReadAsync(string storagePath, CancellationToken ct = default)
    {
        var fullPath = ResolveSafeFullPath(storagePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Stored document was not found.", storagePath);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
    {
        var fullPath = ResolveSafeFullPath(storagePath);
        if (File.Exists(fullPath))
            File.Delete(fullPath);

        return Task.CompletedTask;
    }

    private string ResolveSafeFullPath(string relativeStoragePath)
    {
        if (string.IsNullOrWhiteSpace(relativeStoragePath))
            throw new ArgumentException("Storage path is required.", nameof(relativeStoragePath));

        if (Path.IsPathRooted(relativeStoragePath) ||
            relativeStoragePath.StartsWith('/') ||
            relativeStoragePath.StartsWith('\\') ||
            relativeStoragePath.Contains(':'))
        {
            throw new InvalidOperationException("Absolute or drive-qualified storage paths are not allowed.");
        }

        var normalized = relativeStoragePath.Replace('\\', '/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(s => s is ".." or "."))
            throw new InvalidOperationException("Path traversal segments are not allowed in storage paths.");

        var platformRelative = Path.Combine(segments);
        var combined = Path.GetFullPath(Path.Combine(_rootDirectory, platformRelative));
        var rootWithSep = _rootDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? _rootDirectory
            : _rootDirectory + Path.DirectorySeparatorChar;

        if (!combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Path traversal outside document storage root is forbidden.");

        return combined;
    }

    private static string ResolveRootPath(IConfiguration configuration)
    {
        var configured = configuration?["DocIntel:StorageRoot"];
        return !string.IsNullOrWhiteSpace(configured)
            ? configured
            : Path.Combine(AppContext.BaseDirectory, "App_Data", "docintel-uploads");
    }
}
