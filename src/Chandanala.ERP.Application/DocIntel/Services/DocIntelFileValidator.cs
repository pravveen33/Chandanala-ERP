namespace Chandanala.ERP.Application.DocIntel.Services;

public sealed record DocIntelFileValidationResult(
    bool IsValid,
    string? ErrorCode,
    string? ErrorMessage,
    string NormalizedExtension,
    string ResolvedContentType);

/// <summary>
/// Shared file extension, MIME type, and upload-size validator used by all DocIntel intake paths
/// (file upload, mobile camera, printer scanner bridge, and scan inbox watch folder).
/// </summary>
public static class DocIntelFileValidator
{
    public const long MaxUploadBytes = DocumentIngestionService.DefaultMaxUploadBytes;

    public static readonly IReadOnlySet<string> AllowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf",
        ".png",
        ".jpg",
        ".jpeg",
        ".webp",
        ".tif",
        ".tiff"
    };

    public static readonly IReadOnlySet<string> AllowedContentTypes =
        DocumentIngestionService.AllowedContentTypes;

    public static string ResolveContentType(string? candidateContentType, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(candidateContentType))
        {
            var normalized = candidateContentType.Split(';', 2)[0].Trim();
            if (AllowedContentTypes.Contains(normalized))
            {
                return normalized.ToLowerInvariant();
            }
        }

        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        return extension switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".tif" or ".tiff" => "image/tiff",
            _ => "application/octet-stream"
        };
    }

    public static DocIntelFileValidationResult Validate(
        string? fileName,
        string? candidateContentType,
        long fileSizeBytes,
        long maxUploadBytes = MaxUploadBytes)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return new DocIntelFileValidationResult(
                false,
                "empty_filename",
                "File name is required.",
                string.Empty,
                string.Empty);
        }

        var safeName = Path.GetFileName(fileName);
        var ext = Path.GetExtension(safeName).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
        {
            return new DocIntelFileValidationResult(
                false,
                "unsupported_extension",
                $"Unsupported file type '{ext}'. Allowed: .pdf, .jpg, .jpeg, .png, .webp, .tif, .tiff.",
                ext,
                string.Empty);
        }

        if (!string.IsNullOrWhiteSpace(candidateContentType))
        {
            var normalizedCandidate = candidateContentType.Split(';', 2)[0].Trim();
            if (!normalizedCandidate.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase) &&
                !AllowedContentTypes.Contains(normalizedCandidate))
            {
                return new DocIntelFileValidationResult(
                    false,
                    "unsupported_mime_type",
                    $"Unsupported MIME type '{normalizedCandidate}'.",
                    ext,
                    normalizedCandidate);
            }
        }

        var resolvedContentType = ResolveContentType(candidateContentType, safeName);
        if (!AllowedContentTypes.Contains(resolvedContentType))
        {
            return new DocIntelFileValidationResult(
                false,
                "unsupported_mime_type",
                $"Unsupported MIME type '{resolvedContentType}'.",
                ext,
                resolvedContentType);
        }

        if (fileSizeBytes <= 0)
        {
            return new DocIntelFileValidationResult(
                false,
                "empty_file",
                "File must not be empty.",
                ext,
                resolvedContentType);
        }

        if (fileSizeBytes > maxUploadBytes)
        {
            return new DocIntelFileValidationResult(
                false,
                "file_too_large",
                $"File exceeds the maximum allowed size of {maxUploadBytes} bytes.",
                ext,
                resolvedContentType);
        }

        return new DocIntelFileValidationResult(
            true,
            null,
            null,
            ext,
            resolvedContentType);
    }
}
