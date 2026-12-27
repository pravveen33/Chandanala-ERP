using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Core;

public sealed class PrinterProfile : AuditableEntity
{
    private PrinterProfile()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public PrinterCategory Category { get; private set; } = PrinterCategory.Laser;

    public string LocationRole { get; private set; } = string.Empty;

    public PrinterConnectionType ConnectionType { get; private set; } = PrinterConnectionType.Browser;

    public PaperSizeOption PaperSize { get; private set; } = PaperSizeOption.A4;

    public bool IsDefault { get; private set; }

    public string PrintQuality { get; private set; } = "Normal";

    public bool IsEnabled { get; private set; } = true;

    public string? LastTestStatus { get; private set; }

    public static PrinterProfile Create(
        string name,
        PrinterCategory category,
        string locationRole,
        PrinterConnectionType connectionType,
        PaperSizeOption paperSize,
        bool isDefault = false,
        string printQuality = "Normal",
        bool isEnabled = true)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Printer name is required.", nameof(name));

        return new PrinterProfile
        {
            Name = name.Trim(),
            Category = category,
            LocationRole = string.IsNullOrWhiteSpace(locationRole) ? "General" : locationRole.Trim(),
            ConnectionType = connectionType,
            PaperSize = paperSize,
            IsDefault = isDefault,
            PrintQuality = string.IsNullOrWhiteSpace(printQuality) ? "Normal" : printQuality.Trim(),
            IsEnabled = isEnabled
        };
    }

    public void Update(
        string name,
        PrinterCategory category,
        string locationRole,
        PrinterConnectionType connectionType,
        PaperSizeOption paperSize,
        bool isDefault,
        string printQuality,
        bool isEnabled)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Printer name is required.", nameof(name));

        Name = name.Trim();
        Category = category;
        LocationRole = string.IsNullOrWhiteSpace(locationRole) ? "General" : locationRole.Trim();
        ConnectionType = connectionType;
        PaperSize = paperSize;
        IsDefault = isDefault;
        PrintQuality = string.IsNullOrWhiteSpace(printQuality) ? "Normal" : printQuality.Trim();
        IsEnabled = isEnabled;
    }

    public void RecordTestStatus(string status)
    {
        LastTestStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim();
    }

    public void SetEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
    }
}
