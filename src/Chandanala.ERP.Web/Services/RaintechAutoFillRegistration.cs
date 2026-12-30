using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Application.Medicines.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Web.Services;

/// <summary>
/// Registers <see cref="RaintechDraftAutoFillProvider"/> from optional <c>Raintech:ExportPath</c> configuration.
/// Safe no-op when unconfigured, missing, or unreadable; never writes to live catalog tables.
/// </summary>
public static class RaintechAutoFillRegistration
{
    public const string ExportPathConfigKey = "Raintech:ExportPath";
    public const string ItemMasterFileNameConfigKey = "Raintech:ItemMasterFileName";

    public static IServiceCollection AddRaintechAutoFillProvider(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var exportPath = configuration[ExportPathConfigKey]?.Trim();
        if (string.IsNullOrWhiteSpace(exportPath) || !Directory.Exists(exportPath))
            return services;

        var optionalItemMaster = configuration[ItemMasterFileNameConfigKey]?.Trim();
        if (string.IsNullOrWhiteSpace(optionalItemMaster))
            optionalItemMaster = null;

        try
        {
            var fiscalYearDirs = Directory.GetDirectories(exportPath)
                .Select(dir => (DirectoryPath: dir, FiscalYear: Path.GetFileName(dir)))
                .Where(d => d.FiscalYear.StartsWith("FY", StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.FiscalYear, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (fiscalYearDirs.Count == 0)
            {
                fiscalYearDirs.Add((exportPath, Path.GetFileName(exportPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))));
            }

            var drafts = RaintechProductCatalogDraftMapper.MapFromFiscalYearDirectories(
                fiscalYearDirs,
                optionalItemMasterFileName: optionalItemMaster);

            if (drafts.Count > 0)
            {
                services.AddSingleton<IMedicineAutoFillProvider>(new RaintechDraftAutoFillProvider(drafts));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            // Keep startup resilient when an optional legacy export folder is unavailable or unreadable.
        }

        return services;
    }
}
