using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Core.Printing;

public sealed class PrintConfigurationService : IPrintConfigurationService
{
    private readonly ICoreDbContext _coreDb;

    public PrintConfigurationService(ICoreDbContext coreDb)
    {
        _coreDb = coreDb ?? throw new ArgumentNullException(nameof(coreDb));
    }

    public async Task<PrintConfiguration> GetConfigurationAsync(
        PrintProfileType profileType,
        CancellationToken cancellationToken = default)
    {
        var existing = await _coreDb.PrintConfigurations
            .FirstOrDefaultAsync(x => x.ProfileType == profileType, cancellationToken);

        return existing ?? PrintConfiguration.CreateDefault(profileType);
    }

    public async Task<PrintConfiguration> SaveConfigurationAsync(
        PrintConfigurationInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (input.Copies < 1)
            throw new ArgumentOutOfRangeException(nameof(input.Copies), "Copies must be at least 1.");

        if (input.MarginTopMm < 0m || input.MarginRightMm < 0m || input.MarginBottomMm < 0m || input.MarginLeftMm < 0m)
            throw new ArgumentOutOfRangeException(nameof(input.MarginTopMm), "Margins cannot be negative.");

        var entity = await _coreDb.PrintConfigurations
            .FirstOrDefaultAsync(x => x.ProfileType == input.ProfileType, cancellationToken);

        if (entity is null)
        {
            entity = PrintConfiguration.CreateDefault(input.ProfileType);
            _coreDb.PrintConfigurations.Add(entity);
        }

        entity.Update(
            input.PaperSize,
            input.Orientation,
            input.Copies,
            input.MarginTopMm,
            input.MarginRightMm,
            input.MarginBottomMm,
            input.MarginLeftMm,
            input.FontScale,
            input.ShowLogo,
            input.ShowAiPharmacistIcon,
            input.ShowGstDetails,
            input.ShowBarcodeQr,
            input.PreviewBeforePrint,
            input.AutoPrint,
            input.DuplicateWatermarkText,
            input.HeaderText,
            input.FooterText,
            input.CustomTerms,
            input.DefaultPrinterProfileId);

        await _coreDb.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task<IReadOnlyList<PrinterProfile>> ListPrintersAsync(
        CancellationToken cancellationToken = default)
    {
        return await _coreDb.PrinterProfiles
            .AsNoTracking()
            .OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<PrinterProfile> SavePrinterAsync(
        PrinterProfileInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (string.IsNullOrWhiteSpace(input.Name))
            throw new ArgumentException("Printer name is required.", nameof(input.Name));

        PrinterProfile? entity = null;
        if (input.Id.HasValue && input.Id.Value != Guid.Empty)
        {
            entity = await _coreDb.PrinterProfiles
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value, cancellationToken);
        }

        if (entity is null)
        {
            entity = PrinterProfile.Create(
                input.Name,
                input.Category,
                input.LocationRole,
                input.ConnectionType,
                input.PaperSize,
                input.IsDefault,
                input.PrintQuality,
                input.IsEnabled);
            _coreDb.PrinterProfiles.Add(entity);
        }
        else
        {
            entity.Update(
                input.Name,
                input.Category,
                input.LocationRole,
                input.ConnectionType,
                input.PaperSize,
                input.IsDefault,
                input.PrintQuality,
                input.IsEnabled);
        }

        await _coreDb.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task<PrinterProfile> SetPrinterEnabledAsync(
        Guid printerId,
        bool isEnabled,
        CancellationToken cancellationToken = default)
    {
        var entity = await _coreDb.PrinterProfiles
            .FirstOrDefaultAsync(x => x.Id == printerId, cancellationToken)
            ?? throw new InvalidOperationException($"Printer profile '{printerId}' was not found.");

        entity.SetEnabled(isEnabled);
        await _coreDb.SaveChangesAsync(cancellationToken);
        return entity;
    }
}
