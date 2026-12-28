namespace ChandanalaCore.Inventory;

public static class StripStockMath
{
    public static int ToTablets(int strips, int looseTablets, int tabletsPerStrip)
    {
        if (tabletsPerStrip <= 0)
            throw new ArgumentOutOfRangeException(nameof(tabletsPerStrip), tabletsPerStrip, "Tablets per strip must be greater than zero.");

        if (strips < 0)
            throw new ArgumentOutOfRangeException(nameof(strips), strips, "Strips cannot be negative.");

        if (looseTablets < 0)
            throw new ArgumentOutOfRangeException(nameof(looseTablets), looseTablets, "Loose tablets cannot be negative.");

        return checked((strips * tabletsPerStrip) + looseTablets);
    }

    public static (int Strips, int LooseTablets) SplitTablets(int totalTablets, int tabletsPerStrip)
    {
        if (tabletsPerStrip <= 0)
            throw new ArgumentOutOfRangeException(nameof(tabletsPerStrip), tabletsPerStrip, "Tablets per strip must be greater than zero.");

        if (totalTablets < 0)
            throw new ArgumentOutOfRangeException(nameof(totalTablets), totalTablets, "Total tablets cannot be negative.");

        return Math.DivRem(totalTablets, tabletsPerStrip);
    }
}
