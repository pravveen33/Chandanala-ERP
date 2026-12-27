namespace Chandanala.ERP.Domain.Core;

public enum PrintProfileType
{
    Retail = 1,
    Wholesale = 2,
    Barcode = 3,
    Label = 4
}

public enum PaperSizeOption
{
    Thermal80mm = 1,
    A5 = 2,
    A4 = 3
}

public enum PaperOrientation
{
    Portrait = 1,
    Landscape = 2
}

public enum PrintFontScale
{
    Small = 1,
    Normal = 2,
    Large = 3
}

public enum PrinterCategory
{
    Thermal = 1,
    Laser = 2,
    Inkjet = 3,
    Barcode = 4,
    Label = 5
}

public enum PrinterConnectionType
{
    Browser = 1,
    Network = 2,
    Usb = 3,
    WindowsSpooler = 4
}
