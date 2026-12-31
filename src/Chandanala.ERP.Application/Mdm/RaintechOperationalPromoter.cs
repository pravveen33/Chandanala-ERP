using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Domain.Mdm;
using ChandanalaCore.Inventory;

namespace Chandanala.ERP.Application.Mdm;

public sealed record RaintechPromotionRequest(
    IReadOnlyList<(string DirectoryPath, string FiscalYear)> FiscalYearDirectories,
    bool DryRun = true,
    IReadOnlySet<string>? AmbiguousProductIds = null,
    DateTimeOffset? TimestampUtc = null);

public sealed record RaintechSupplierPromotion(
    Guid Id,
    string SupplierCode,
    string SupplierName,
    string ExternalSupplierId);

public sealed record RaintechMedicinePromotion(
    Guid Id,
    string MedicineCode,
    string BrandName,
    string GenericName,
    string ExternalProductId,
    string? HsnCode,
    string? ManufacturerName,
    string? PackSize,
    bool IsAmbiguous,
    bool MissingProductNameFallback);

public sealed record RaintechPurchasePromotion(
    Guid Id,
    string PurchaseNumber,
    Guid SupplierId,
    string InvoiceNumber,
    DateOnly InvoiceDate,
    DateOnly PurchaseDate,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal GstAmount,
    decimal OtherCharges,
    decimal RoundOff,
    decimal GrandTotal,
    string FiscalYear);

public sealed record RaintechPurchaseItemPromotion(
    Guid Id,
    Guid PurchaseId,
    Guid MedicineId,
    string ExternalProductId,
    string BatchNumber,
    DateOnly? ManufactureDate,
    DateOnly ExpiryDate,
    decimal PurchaseRate,
    decimal Mrp,
    decimal? Ptr,
    decimal? Pts,
    decimal SellingPrice,
    decimal GstPercentage,
    int Quantity,
    int FreeQuantity,
    decimal DiscountPercentage,
    decimal LineTotal,
    bool HadInvertedMfgDate);

public sealed record RaintechBatchPromotion(
    Guid MedicineId,
    string BatchNumber,
    DateOnly? ManufactureDate,
    DateOnly ExpiryDate,
    decimal PurchaseRate,
    decimal Mrp,
    decimal? Ptr,
    decimal? Pts,
    decimal SellingPrice,
    decimal GstPercentage,
    int QuantityReceived,
    int QuantityAvailable,
    Guid PurchaseId);

public sealed record RaintechStockLedgerPromotion(
    Guid EntryId,
    Guid ProductId,
    string BatchNumber,
    DateOnly ExpiryDate,
    int TabletsPerStrip,
    int DeltaTablets,
    StockMovementType Type,
    string ReferenceDocNo,
    DateTimeOffset CreatedAtUtc);

public sealed record RaintechPromotionSummary(
    bool DryRun,
    int SuppliersInserted,
    int SuppliersSkipped,
    int MedicinesInserted,
    int MedicinesSkipped,
    int PurchasesInserted,
    int PurchasesSkipped,
    int PurchaseItemsInserted,
    int BatchesCreatedOrUpdated,
    int StockLedgerEntriesInserted,
    int StockLedgerEntriesSkipped,
    int QuarantinedAmbiguousLines,
    int InvertedMfgDatesCleared,
    int CrossFyNamesResolved,
    int MissingNameFallbacks,
    IReadOnlyList<ReconciliationExceptionEntry> EmittedWarnings);

public interface IRaintechOperationalPromotionStore
{
    bool SupplierExists(string supplierCode);
    void AddSupplier(RaintechSupplierPromotion supplier);

    bool MedicineExists(string medicineCode);
    void AddMedicine(RaintechMedicinePromotion medicine);

    bool PurchaseExists(string purchaseNumber);
    void AddPurchase(RaintechPurchasePromotion purchase, IReadOnlyList<RaintechPurchaseItemPromotion> items);

    void UpsertBatchReceipt(
        Guid medicineId,
        string batchNumber,
        DateOnly? manufactureDate,
        DateOnly expiryDate,
        decimal purchaseRate,
        decimal mrp,
        decimal sellingPrice,
        decimal gstPercentage,
        int receivedQuantity,
        Guid purchaseId);

    bool StockLedgerEntryExists(Guid productId, string batchNumber, string referenceDocNo, StockMovementType type);
    void AddStockLedgerEntry(RaintechStockLedgerPromotion entry);

    void RecordException(ReconciliationExceptionEntry entry);
}

public sealed class InMemoryRaintechOperationalPromotionStore : IRaintechOperationalPromotionStore
{
    private readonly Dictionary<string, RaintechSupplierPromotion> _suppliers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RaintechMedicinePromotion> _medicines = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RaintechPurchasePromotion> _purchases = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<RaintechPurchaseItemPromotion> _purchaseItems = [];
    private readonly Dictionary<(Guid MedicineId, string BatchNumber), RaintechBatchPromotion> _batches = [];
    private readonly List<RaintechStockLedgerPromotion> _ledger = [];
    private readonly HashSet<(Guid ProductId, string BatchNumber, string RefNo, StockMovementType Type)> _ledgerKeys = [];
    private readonly List<ReconciliationExceptionEntry> _exceptions = [];

    public IReadOnlyCollection<RaintechSupplierPromotion> Suppliers => _suppliers.Values;
    public IReadOnlyCollection<RaintechMedicinePromotion> Medicines => _medicines.Values;
    public IReadOnlyCollection<RaintechPurchasePromotion> Purchases => _purchases.Values;
    public IReadOnlyList<RaintechPurchaseItemPromotion> PurchaseItems => _purchaseItems;
    public IReadOnlyCollection<RaintechBatchPromotion> Batches => _batches.Values;
    public IReadOnlyList<RaintechStockLedgerPromotion> LedgerEntries => _ledger;
    public IReadOnlyList<ReconciliationExceptionEntry> Exceptions => _exceptions;

    public bool SupplierExists(string supplierCode) => _suppliers.ContainsKey(supplierCode);

    public void AddSupplier(RaintechSupplierPromotion supplier) => _suppliers.TryAdd(supplier.SupplierCode, supplier);

    public bool MedicineExists(string medicineCode) => _medicines.ContainsKey(medicineCode);

    public void AddMedicine(RaintechMedicinePromotion medicine) => _medicines.TryAdd(medicine.MedicineCode, medicine);

    public bool PurchaseExists(string purchaseNumber) => _purchases.ContainsKey(purchaseNumber);

    public void AddPurchase(RaintechPurchasePromotion purchase, IReadOnlyList<RaintechPurchaseItemPromotion> items)
    {
        if (_purchases.TryAdd(purchase.PurchaseNumber, purchase))
        {
            _purchaseItems.AddRange(items);
        }
    }

    public void UpsertBatchReceipt(
        Guid medicineId,
        string batchNumber,
        DateOnly? manufactureDate,
        DateOnly expiryDate,
        decimal purchaseRate,
        decimal mrp,
        decimal sellingPrice,
        decimal gstPercentage,
        int receivedQuantity,
        Guid purchaseId)
    {
        var key = (medicineId, batchNumber.ToUpperInvariant());
        if (_batches.TryGetValue(key, out var existing))
        {
            _batches[key] = existing with
            {
                ManufactureDate = existing.ManufactureDate ?? manufactureDate,
                ExpiryDate = expiryDate,
                PurchaseRate = purchaseRate,
                Mrp = mrp,
                Ptr = null,
                Pts = null,
                SellingPrice = sellingPrice,
                GstPercentage = gstPercentage,
                QuantityReceived = existing.QuantityReceived + receivedQuantity,
                QuantityAvailable = existing.QuantityAvailable + receivedQuantity
            };
        }
        else
        {
            _batches[key] = new RaintechBatchPromotion(
                MedicineId: medicineId,
                BatchNumber: batchNumber,
                ManufactureDate: manufactureDate,
                ExpiryDate: expiryDate,
                PurchaseRate: purchaseRate,
                Mrp: mrp,
                Ptr: null,
                Pts: null,
                SellingPrice: sellingPrice,
                GstPercentage: gstPercentage,
                QuantityReceived: receivedQuantity,
                QuantityAvailable: receivedQuantity,
                PurchaseId: purchaseId);
        }
    }

    public bool StockLedgerEntryExists(Guid productId, string batchNumber, string referenceDocNo, StockMovementType type) =>
        _ledgerKeys.Contains((productId, batchNumber.ToUpperInvariant(), referenceDocNo.ToUpperInvariant(), type));

    public void AddStockLedgerEntry(RaintechStockLedgerPromotion entry)
    {
        var key = (entry.ProductId, entry.BatchNumber.ToUpperInvariant(), entry.ReferenceDocNo.ToUpperInvariant(), entry.Type);
        if (_ledgerKeys.Add(key))
        {
            _ledger.Add(entry);
        }
    }

    public void RecordException(ReconciliationExceptionEntry entry) => _exceptions.Add(entry);
}

/// <summary>
/// Deterministic, idempotent operational promoter converting verified Raintech staging archives
/// into Suppliers, Medicines, Purchases/PurchaseItems, Batches, and append-only StockLedgerEntries.
/// Defaults to <see cref="RaintechPromotionRequest.DryRun"/> = true and uses
/// <see cref="StockMovementType.PurchaseStrip"/> for purchase receipts.
/// </summary>
public sealed class RaintechOperationalPromoter
{
    public const string SourceSystem = "RAINTECH";
    public const string InvertedMfgDateExceptionCode = "EXC-INVERTED-MFG-DATE";

    private readonly IRaintechOperationalPromotionStore _store;

    public RaintechOperationalPromoter(IRaintechOperationalPromotionStore? store = null)
    {
        _store = store ?? new InMemoryRaintechOperationalPromotionStore();
    }

    public RaintechPromotionSummary Promote(RaintechPromotionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var targetStore = request.DryRun
            ? new InMemoryRaintechOperationalPromotionStore()
            : _store;

        var nowUtc = request.TimestampUtc ?? DateTimeOffset.UtcNow;
        var orderedDirs = request.FiscalYearDirectories
            .Where(d => !string.IsNullOrWhiteSpace(d.DirectoryPath) && Directory.Exists(d.DirectoryPath))
            .OrderBy(d => d.FiscalYear, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Pre-scan ambiguous ProductIDs from Exceptions/EXC-*.csv and caller override
        var ambiguousProductIds = new HashSet<string>(
            request.AmbiguousProductIds?.Select(id => id.Trim()) ?? [],
            StringComparer.OrdinalIgnoreCase);

        // Pre-scan cross-FY ProductID -> ProductName (latest FY wins)
        var productNamesById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var loadedYears = new List<LoadedFiscalYear>(orderedDirs.Count);

        foreach (var (dir, fy) in orderedDirs)
        {
            var purchases = ReadCsvRowsReadOnly(Path.Combine(dir, "Purchases.csv"));
            var details = ReadCsvRowsReadOnly(Path.Combine(dir, "Purchase_Details.csv"));
            var exceptionsDir = Path.Combine(dir, "Exceptions");

            if (Directory.Exists(exceptionsDir))
            {
                foreach (var excFile in Directory.GetFiles(exceptionsDir, "EXC-*.csv"))
                {
                    foreach (var row in ReadCsvRowsReadOnly(excFile))
                    {
                        var pid = CleanTrim(GetValue(row, "ProductID", "ProductId"));
                        if (!string.IsNullOrEmpty(pid))
                        {
                            ambiguousProductIds.Add(pid);
                        }
                    }
                }
            }

            foreach (var row in details)
            {
                var pid = CleanTrim(GetValue(row, "ProductID", "ProductId"));
                var pname = CleanTrim(GetValue(row, "ProductName", "ProdName"));
                if (!string.IsNullOrEmpty(pid) && !string.IsNullOrEmpty(pname))
                {
                    productNamesById[pid] = pname;
                }
            }

            loadedYears.Add(new LoadedFiscalYear(fy.Trim(), purchases, details));
        }

        int suppliersInserted = 0, suppliersSkipped = 0;
        int medicinesInserted = 0, medicinesSkipped = 0;
        int purchasesInserted = 0, purchasesSkipped = 0, purchaseItemsInserted = 0;
        int batchesUpdated = 0;
        int ledgerInserted = 0, ledgerSkipped = 0;
        int quarantinedLines = 0, invertedDates = 0;
        int crossFyResolved = 0, missingFallbacks = 0;
        var warnings = new List<ReconciliationExceptionEntry>();

        // Step 1: Suppliers (RT-SUP-{trimmedSupplierId})
        var supplierIdsByExternal = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var year in loadedYears)
        {
            foreach (var row in year.Purchases)
            {
                var extSupId = CleanTrim(GetValue(row, "SupplierID", "SupplierId"));
                if (string.IsNullOrEmpty(extSupId) || supplierIdsByExternal.ContainsKey(extSupId))
                    continue;

                var supCode = Truncate($"RT-SUP-{extSupId}", 30);
                var supId = CreateDeterministicGuid($"{SourceSystem}|{(int)ExternalEntityType.Supplier}|{extSupId.ToUpperInvariant()}");
                supplierIdsByExternal[extSupId] = supId;

                if (targetStore.SupplierExists(supCode))
                {
                    suppliersSkipped++;
                    continue;
                }

                targetStore.AddSupplier(new RaintechSupplierPromotion(
                    Id: supId,
                    SupplierCode: supCode,
                    SupplierName: $"Raintech Supplier {extSupId}",
                    ExternalSupplierId: extSupId));
                suppliersInserted++;
            }
        }

        // Step 2: Medicines (RT-{trimmedProductId})
        var medicineIdsByExternal = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var seenProducts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var year in loadedYears)
        {
            foreach (var row in year.Details)
            {
                var extProdId = CleanTrim(GetValue(row, "ProductID", "ProductId"));
                if (string.IsNullOrEmpty(extProdId) || !seenProducts.Add(extProdId))
                    continue;

                var rowName = CleanTrim(GetValue(row, "ProductName", "ProdName"));
                string brandName;
                var isFallback = false;

                if (!string.IsNullOrEmpty(rowName))
                {
                    brandName = rowName;
                }
                else if (productNamesById.TryGetValue(extProdId, out var crossName))
                {
                    brandName = crossName;
                    crossFyResolved++;
                }
                else
                {
                    brandName = $"RAINTECH-PRODUCT-{extProdId}";
                    isFallback = true;
                    missingFallbacks++;
                }

                var medCode = Truncate($"RT-{extProdId}", 50);
                var medId = CreateDeterministicGuid($"{SourceSystem}|{(int)ExternalEntityType.Product}|{extProdId.ToUpperInvariant()}");
                medicineIdsByExternal[extProdId] = medId;

                if (targetStore.MedicineExists(medCode))
                {
                    medicinesSkipped++;
                    continue;
                }

                targetStore.AddMedicine(new RaintechMedicinePromotion(
                    Id: medId,
                    MedicineCode: medCode,
                    BrandName: brandName,
                    GenericName: brandName,
                    ExternalProductId: extProdId,
                    HsnCode: null,
                    ManufacturerName: null,
                    PackSize: null,
                    IsAmbiguous: ambiguousProductIds.Contains(extProdId),
                    MissingProductNameFallback: isFallback));
                medicinesInserted++;
            }
        }

        // Steps 3, 4, 5: Purchases/Items -> Batches -> Append-Only StockLedgerEntries
        foreach (var year in loadedYears)
        {
            var fyShort = CompactFiscalYear(year.FiscalYear);
            var detailsByInvoice = year.Details
                .Select(r => (Key: CleanTrim(GetValue(r, "InvoiceNo", "PInv", "InvoiceNumber")), Row: r))
                .Where(x => !string.IsNullOrEmpty(x.Key))
                .GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Row).ToList(), StringComparer.OrdinalIgnoreCase);

            foreach (var pRow in year.Purchases)
            {
                var stId = CleanTrim(GetValue(pRow, "ST_ID", "StId", "PurchaseId"));
                var invoiceNo = CleanTrim(GetValue(pRow, "InvoiceNo", "InvoiceNumber", "InvNo"));
                var extSupId = CleanTrim(GetValue(pRow, "SupplierID", "SupplierId"));
                if (string.IsNullOrEmpty(invoiceNo) || string.IsNullOrEmpty(extSupId))
                    continue;

                var purchaseKey = string.IsNullOrEmpty(stId) ? invoiceNo : stId;
                var purchaseNumber = Truncate($"RT-{fyShort}-{purchaseKey}", 50);

                if (targetStore.PurchaseExists(purchaseNumber))
                {
                    purchasesSkipped++;
                    continue;
                }

                var purchaseId = CreateDeterministicGuid($"PUR|{SourceSystem}|{year.FiscalYear}|{purchaseNumber.ToUpperInvariant()}");
                var supplierId = supplierIdsByExternal[extSupId];
                var invoiceDate = ParseDateOnly(GetValue(pRow, "SupplierInvoiceDate", "Date", "PurchaseDate"), new DateOnly(2022, 4, 1));
                var purchaseDate = ParseDateOnly(GetValue(pRow, "Date", "PurchaseDate", "SupplierInvoiceDate"), invoiceDate);

                var cgst = ParseDecimal(GetValue(pRow, "CGST", "CGSTAmt"));
                var sgst = ParseDecimal(GetValue(pRow, "SGST", "SGSTAmt"));
                var igst = ParseDecimal(GetValue(pRow, "IGST", "IGSTAmt"));
                var subtotal = ParseDecimal(GetValue(pRow, "SubTotal"));
                var otherCharges = ParseDecimal(GetValue(pRow, "OtherCharges")) + ParseDecimal(GetValue(pRow, "FreightCharges"));
                var roundOff = ParseDecimal(GetValue(pRow, "RoundOff"));
                var grandTotal = ParseDecimal(GetValue(pRow, "GrandTotal"));

                var header = new RaintechPurchasePromotion(
                    Id: purchaseId,
                    PurchaseNumber: purchaseNumber,
                    SupplierId: supplierId,
                    InvoiceNumber: Truncate(invoiceNo, 80),
                    InvoiceDate: invoiceDate,
                    PurchaseDate: purchaseDate,
                    Subtotal: subtotal,
                    DiscountAmount: 0m,
                    GstAmount: cgst + sgst + igst,
                    OtherCharges: otherCharges,
                    RoundOff: roundOff,
                    GrandTotal: grandTotal,
                    FiscalYear: year.FiscalYear);

                var detailRows = detailsByInvoice.TryGetValue(invoiceNo, out var matchedDetails)
                    ? matchedDetails
                    : [];

                var items = new List<RaintechPurchaseItemPromotion>(detailRows.Count);
                foreach (var dRow in detailRows)
                {
                    var extProdId = CleanTrim(GetValue(dRow, "ProductID", "ProductId"));
                    if (string.IsNullOrEmpty(extProdId) || !medicineIdsByExternal.TryGetValue(extProdId, out var medId))
                        continue;

                    var batchNo = CleanTrim(GetValue(dRow, "BatchNo", "BatchNumber"));
                    if (string.IsNullOrEmpty(batchNo))
                        batchNo = $"DEFAULT-{extProdId}";
                    batchNo = Truncate(batchNo, 60);

                    var rawMfg = TryParseDateOnly(GetValue(dRow, "MfgDate"));
                    var expDate = ParseDateOnly(GetValue(dRow, "ExpiryDate"), purchaseDate.AddYears(1));
                    var hadInverted = false;
                    if (rawMfg.HasValue && rawMfg.Value > expDate)
                    {
                        rawMfg = null;
                        hadInverted = true;
                        invertedDates++;

                        var warning = new ReconciliationExceptionEntry(
                            BatchId: $"PROMOTE-{year.FiscalYear}",
                            SourceFiscalYear: year.FiscalYear,
                            SourceFile: "Purchase_Details.csv",
                            EntityType: ExternalEntityType.PurchaseLine,
                            NormalizedKey: $"{SourceSystem}|{year.FiscalYear}|{purchaseNumber.ToUpperInvariant()}|{extProdId.ToUpperInvariant()}|{batchNo.ToUpperInvariant()}",
                            ExceptionCode: InvertedMfgDateExceptionCode,
                            Reason: $"Inverted MfgDate > ExpiryDate ({expDate:yyyy-MM-dd}); cleared ManufactureDate to null without aborting.",
                            Severity: ReconciliationExceptionSeverity.Warning,
                            Status: ExternalReferenceStatus.PendingReview,
                            RecordedAtUtc: nowUtc);
                        warnings.Add(warning);
                        targetStore.RecordException(warning);
                    }

                    var qty = ParseWholeQuantity(GetValue(dRow, "Qty", "Quantity"));
                    var freeQty = ParseWholeQuantity(GetValue(dRow, "FreeQty"));
                    var totalUnits = qty + freeQty;
                    if (totalUnits <= 0)
                        continue;

                    var purchaseRate = ParseDecimal(GetValue(dRow, "Price", "PurchaseRate"));
                    var mrp = ParseDecimal(GetValue(dRow, "MRP", "Mrp"));
                    var salesRate = ParseDecimal(GetValue(dRow, "SalesRate", "SellingPrice"));
                    var gstPct = ParseDecimal(GetValue(dRow, "CGSTPer"))
                        + ParseDecimal(GetValue(dRow, "SGSTPer"))
                        + ParseDecimal(GetValue(dRow, "IGSTPer"));
                    var discPct = ParseDecimal(GetValue(dRow, "DiscountPer"));
                    var lineTotal = ParseDecimal(GetValue(dRow, "TotalAmount"));

                    var itemId = CreateDeterministicGuid($"PITEM|{SourceSystem}|{purchaseNumber}|{extProdId}|{batchNo}|{items.Count}");
                    items.Add(new RaintechPurchaseItemPromotion(
                        Id: itemId,
                        PurchaseId: purchaseId,
                        MedicineId: medId,
                        ExternalProductId: extProdId,
                        BatchNumber: batchNo,
                        ManufactureDate: rawMfg,
                        ExpiryDate: expDate,
                        PurchaseRate: purchaseRate,
                        Mrp: mrp,
                        Ptr: null,
                        Pts: null,
                        SellingPrice: salesRate,
                        GstPercentage: gstPct,
                        Quantity: Math.Max(0, qty),
                        FreeQuantity: Math.Max(0, freeQty),
                        DiscountPercentage: discPct,
                        LineTotal: lineTotal,
                        HadInvertedMfgDate: hadInverted));
                }

                targetStore.AddPurchase(header, items);
                purchasesInserted++;
                purchaseItemsInserted += items.Count;

                // Steps 4 & 5: Only run for newly inserted purchases
                foreach (var item in items)
                {
                    if (ambiguousProductIds.Contains(item.ExternalProductId))
                    {
                        quarantinedLines++;
                        continue;
                    }

                    var totalUnits = item.Quantity + item.FreeQuantity;
                    targetStore.UpsertBatchReceipt(
                        medicineId: item.MedicineId,
                        batchNumber: item.BatchNumber,
                        manufactureDate: item.ManufactureDate,
                        expiryDate: item.ExpiryDate,
                        purchaseRate: item.PurchaseRate,
                        mrp: item.Mrp,
                        sellingPrice: item.SellingPrice,
                        gstPercentage: item.GstPercentage,
                        receivedQuantity: totalUnits,
                        purchaseId: header.Id);
                    batchesUpdated++;

                    if (targetStore.StockLedgerEntryExists(
                        item.MedicineId,
                        item.BatchNumber,
                        header.PurchaseNumber,
                        StockMovementType.PurchaseStrip))
                    {
                        ledgerSkipped++;
                        continue;
                    }

                    targetStore.AddStockLedgerEntry(new RaintechStockLedgerPromotion(
                        EntryId: CreateDeterministicGuid($"SLE|{SourceSystem}|{header.PurchaseNumber}|{item.MedicineId}|{item.BatchNumber}|{item.Id}"),
                        ProductId: item.MedicineId,
                        BatchNumber: item.BatchNumber,
                        ExpiryDate: item.ExpiryDate,
                        TabletsPerStrip: 1,
                        DeltaTablets: totalUnits,
                        Type: StockMovementType.PurchaseStrip,
                        ReferenceDocNo: header.PurchaseNumber,
                        CreatedAtUtc: nowUtc));
                    ledgerInserted++;
                }
            }
        }

        return new RaintechPromotionSummary(
            DryRun: request.DryRun,
            SuppliersInserted: suppliersInserted,
            SuppliersSkipped: suppliersSkipped,
            MedicinesInserted: medicinesInserted,
            MedicinesSkipped: medicinesSkipped,
            PurchasesInserted: purchasesInserted,
            PurchasesSkipped: purchasesSkipped,
            PurchaseItemsInserted: purchaseItemsInserted,
            BatchesCreatedOrUpdated: batchesUpdated,
            StockLedgerEntriesInserted: ledgerInserted,
            StockLedgerEntriesSkipped: ledgerSkipped,
            QuarantinedAmbiguousLines: quarantinedLines,
            InvertedMfgDatesCleared: invertedDates,
            CrossFyNamesResolved: crossFyResolved,
            MissingNameFallbacks: missingFallbacks,
            EmittedWarnings: warnings);
    }

    private sealed record LoadedFiscalYear(
        string FiscalYear,
        IReadOnlyList<Dictionary<string, string>> Purchases,
        IReadOnlyList<Dictionary<string, string>> Details);

    private static List<Dictionary<string, string>> ReadCsvRowsReadOnly(string path)
    {
        if (!File.Exists(path))
            return [];

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var content = reader.ReadToEnd().TrimStart('\uFEFF');
        var lines = content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length <= 1)
            return [];

        var headers = RaintechStagingReconciler.SplitCsvLine(lines[0]);
        var rows = new List<Dictionary<string, string>>(lines.Length - 1);
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                continue;

            var cols = RaintechStagingReconciler.SplitCsvLine(lines[i]);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var c = 0; c < headers.Length; c++)
            {
                row[headers[c]] = c < cols.Length ? cols[c] : string.Empty;
            }
            rows.Add(row);
        }

        return rows;
    }

    private static string? GetValue(IReadOnlyDictionary<string, string> row, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (row.TryGetValue(k, out var val))
                return val;
        }
        return null;
    }

    private static string CleanTrim(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string CompactFiscalYear(string fy)
    {
        var digits = new string(fy.Where(char.IsDigit).ToArray());
        return digits.Length >= 6 ? digits[2..6] : (digits.Length > 0 ? digits : "GEN");
    }

    private static DateOnly ParseDateOnly(string? value, DateOnly fallback) =>
        TryParseDateOnly(value) ?? fallback;

    private static DateOnly? TryParseDateOnly(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return DateOnly.FromDateTime(dt);

        return null;
    }

    private static decimal ParseDecimal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0m;

        return decimal.TryParse(value.Trim(), NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0m;
    }

    private static int ParseWholeQuantity(string? value)
    {
        var dec = ParseDecimal(value);
        if (dec <= 0m)
            return 0;

        return (int)Math.Round(dec, 0, MidpointRounding.AwayFromZero);
    }

    private static Guid CreateDeterministicGuid(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return new Guid(hash.AsSpan(0, 16));
    }
}
