namespace ChandanalaCore.Inventory;

public enum StockMovementType
{
    PurchaseStrip = 1,
    SaleStrip = 2,
    SaleLooseTablet = 3,
    ReturnStrip = 4,
    ReturnLooseTablet = 5,
    ExchangeAdjust = 6,
    GodownTransfer = 7,
    ShortageWriteOff = 8
}
