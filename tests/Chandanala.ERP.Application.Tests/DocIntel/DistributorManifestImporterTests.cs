using System.Collections;
using System.Linq.Expressions;
using System.Text;
using System.Text.Json;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.DocIntel;

public sealed class DistributorManifestImporterTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 29, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ImportCsvAsync_ValidAliasesAndExpiryFormats_CreatesZeroTokenDraftProposal()
    {
        var csv =
            "item_name,batch_no,exp_dt,qty,free,pack,mrp,ptr,gst%,hsn\n" +
            "\"Dolo 650, Strip\",B-101,2028-06-30,10,2,1x15,35.00,25.00,12,30049099\n" +
            "Pan 40,B-102,05/27,5,0,1x15,150.00,110.00,12,3004\n" +
            "Azithral 500,B-103,31-03-2029,3,1,1x5,120.00,88.00,12,300420\n";

        var db = new FakeDocIntelDbContext();
        var importer = new DistributorManifestImporter(db, new AlwaysEnabledModuleToggleService(), new FakeTimeProvider(FixedUtc));

        var result = await importer.ImportCsvAsync(new DistributorManifestImportRequest(
            CsvBytes: Encoding.UTF8.GetBytes(csv),
            OriginalFileName: "distributor_bill.csv",
            SupplierCode: "SUP-01",
            InvoiceNumber: "PINV-0001-2026/27",
            InvoiceDate: new DateOnly(2026, 12, 29),
            UploadedBy: "owner",
            TenantId: "org-01"));

        Assert.False(result.IsDuplicate);
        Assert.Equal(3, result.ValidLineCount);
        Assert.Equal(0, result.WarningCount);
        Assert.NotNull(result.ProposalId);

        var run = Assert.Single(db.OcrRunList);
        Assert.Equal(DistributorManifestImporter.ProviderName, run.ProviderName);
        Assert.Equal(1.0m, run.AverageConfidence);

        var proposal = Assert.Single(db.ProposalList);
        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.Equal(DocumentType.PurchaseInvoice, proposal.DocumentType);
        Assert.Equal(1.0m, proposal.OverallConfidence);

        var payload = JsonSerializer.Deserialize<DistributorManifestProposalPayload>(proposal.ProposedPayloadJson);
        Assert.NotNull(payload);
        Assert.Equal("ORG-01", payload!.TenantId);
        Assert.Equal("Dolo 650, Strip", payload.Lines[0].ProductName);
        Assert.Equal(new DateOnly(2028, 6, 30), payload.Lines[0].ExpiryDate);
        Assert.Equal(new DateOnly(2027, 5, 31), payload.Lines[1].ExpiryDate);
        Assert.Equal(new DateOnly(2029, 3, 31), payload.Lines[2].ExpiryDate);
    }

    [Fact]
    public async Task ImportCsvAsync_MalformedRows_EmitsTypedWarningsWithoutDroppingValidRows()
    {
        var csv =
            "ProductName,BatchNo,ExpiryDate,Qty,FreeQty,GstPercent\n" +
            ",B-EMPTY,2027-01-31,5,0,12\n" +
            "Bad Qty Med,B-QTY,2027-01-31,ABC,0,12\n" +
            "Good Med,B-OK,bad-exp,4,-1,99\n";

        var db = new FakeDocIntelDbContext();
        var importer = new DistributorManifestImporter(db, new AlwaysEnabledModuleToggleService(), new FakeTimeProvider(FixedUtc));

        var result = await importer.ImportCsvAsync(new DistributorManifestImportRequest(
            CsvBytes: Encoding.UTF8.GetBytes(csv),
            OriginalFileName: "mixed.csv",
            SupplierCode: "SUP-02",
            InvoiceNumber: "PINV-0002-2026/27",
            InvoiceDate: new DateOnly(2026, 12, 29),
            UploadedBy: "owner"));

        Assert.Equal(1, result.ValidLineCount);
        Assert.Contains(result.Warnings, w => w.Code == "WARN_MISSING_PRODUCT");
        Assert.Contains(result.Warnings, w => w.Code == "WARN_INVALID_QTY");
        Assert.Contains(result.Warnings, w => w.Code == "WARN_INVALID_EXPIRY");
        Assert.Contains(result.Warnings, w => w.Code == "WARN_NEGATIVE_FREE_QTY");
        Assert.Contains(result.Warnings, w => w.Code == "WARN_INVALID_GST");
    }

    [Fact]
    public async Task ImportCsvAsync_ReuploadingSameManifest_ReturnsDuplicateWithoutCreatingSecondProposal()
    {
        var bytes = Encoding.UTF8.GetBytes("ProductName,Qty\nDolo 650,10\n");
        var db = new FakeDocIntelDbContext();
        var importer = new DistributorManifestImporter(db, new AlwaysEnabledModuleToggleService(), new FakeTimeProvider(FixedUtc));
        var req = new DistributorManifestImportRequest(bytes, "bill.csv", "SUP-01", "INV-100", new DateOnly(2026, 12, 29), "owner");

        var first = await importer.ImportCsvAsync(req);
        var second = await importer.ImportCsvAsync(req);

        Assert.False(first.IsDuplicate);
        Assert.True(second.IsDuplicate);
        Assert.Equal(first.BusinessDuplicateKey, second.BusinessDuplicateKey);
        Assert.Equal(first.DocumentId, second.DocumentId);
        Assert.Single(db.DocumentList);
        Assert.Single(db.ProposalList);
    }

    [Fact]
    public void BuildBusinessDuplicateKey_IsDeterministicAndTenantScoped()
    {
        var hash = new string('a', 64);
        var k1 = DistributorManifestImporter.BuildBusinessDuplicateKey(" sup-1 ", " pinv-1 ", new DateOnly(2026, 12, 29), hash);
        var k2 = DistributorManifestImporter.BuildBusinessDuplicateKey("SUP-1", "PINV-1", new DateOnly(2026, 12, 29), hash.ToUpperInvariant());
        var kTenant = DistributorManifestImporter.BuildBusinessDuplicateKey("SUP-1", "PINV-1", new DateOnly(2026, 12, 29), hash, "org-1");

        Assert.Equal(k1, k2);
        Assert.StartsWith("DIST|SUP-1|PINV-1|2026-12-29|AAAAAAAAAAAAAAAA", k1);
        Assert.StartsWith("T:ORG-1|DIST|", kTenant);
    }

    [Fact]
    public async Task ImportManifestAsync_ValidXlsxWithAliasesDateAndNumericCells_CreatesZeroTokenDraftProposal()
    {
        var xlsxBytes = BuildXlsx(wb =>
        {
            // First sheet intentionally empty to verify first non-empty worksheet selection.
            wb.Worksheets.Add("Empty");
            var ws = wb.Worksheets.Add("Manifest");
            ws.Cell(1, 1).Value = "item_name";
            ws.Cell(1, 2).Value = "batch_no";
            ws.Cell(1, 3).Value = "exp_dt";
            ws.Cell(1, 4).Value = "qty";
            ws.Cell(1, 5).Value = "free_qty";
            ws.Cell(1, 6).Value = "pack";
            ws.Cell(1, 7).Value = "mrp";
            ws.Cell(1, 8).Value = "ptr";
            ws.Cell(1, 9).Value = "gst%";
            ws.Cell(1, 10).Value = "hsn";

            ws.Cell(2, 1).Value = "Dolo 650";
            ws.Cell(2, 2).Value = "B-X1";
            ws.Cell(2, 3).Value = new DateTime(2028, 9, 30);
            ws.Cell(2, 4).Value = 12;
            ws.Cell(2, 5).Value = 2;
            ws.Cell(2, 6).Value = "1x15";
            ws.Cell(2, 7).Value = 35.50;
            ws.Cell(2, 8).Value = 24.75;
            ws.Cell(2, 9).Value = 12;
            ws.Cell(2, 10).Value = "30049099";

            // Blank row skipped without false warnings.
            ws.Cell(4, 1).Value = "Pan 40";
            ws.Cell(4, 2).Value = "B-X2";
            ws.Cell(4, 3).Value = "05/27";
            ws.Cell(4, 4).Value = 5;
            ws.Cell(4, 5).Value = 0;
            ws.Cell(4, 6).Value = "1x15";
            ws.Cell(4, 7).Value = 150.00;
            ws.Cell(4, 8).Value = 110.00;
            ws.Cell(4, 9).Value = 12;
            ws.Cell(4, 10).Value = "3004";
        });

        var db = new FakeDocIntelDbContext();
        var importer = new DistributorManifestImporter(db, new AlwaysEnabledModuleToggleService(), new FakeTimeProvider(FixedUtc));

        var result = await importer.ImportManifestAsync(new DistributorManifestImportRequest(
            CsvBytes: xlsxBytes,
            OriginalFileName: "distributor_bill.xlsx",
            SupplierCode: "SUP-X1",
            InvoiceNumber: "PINV-0010-2026/27",
            InvoiceDate: new DateOnly(2026, 12, 29),
            UploadedBy: "owner",
            TenantId: "org-01"));

        Assert.False(result.IsDuplicate);
        Assert.Equal(2, result.ValidLineCount);
        Assert.Equal(0, result.WarningCount);

        var doc = Assert.Single(db.DocumentList);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", doc.ContentType);
        Assert.Equal("DistributorXlsxManifest", doc.SourceChannel);
        Assert.EndsWith(".xlsx", doc.StoragePath);

        var run = Assert.Single(db.OcrRunList);
        Assert.Equal(DistributorManifestImporter.ProviderName, run.ProviderName);
        Assert.Equal(DistributorManifestImporter.XlsxProviderModel, run.ProviderModel);
        Assert.Equal(1.0m, run.AverageConfidence);

        var proposal = Assert.Single(db.ProposalList);
        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.Equal(1.0m, proposal.OverallConfidence);

        var payload = JsonSerializer.Deserialize<DistributorManifestProposalPayload>(proposal.ProposedPayloadJson);
        Assert.NotNull(payload);
        Assert.Equal(2, payload!.TotalRows);
        Assert.Equal(new DateOnly(2028, 9, 30), payload.Lines[0].ExpiryDate);
        Assert.Equal(12m, payload.Lines[0].Quantity);
        Assert.Equal(new DateOnly(2027, 5, 31), payload.Lines[1].ExpiryDate);
    }

    [Fact]
    public async Task ImportManifestAsync_MalformedXlsxRows_EmitsTypedWarningsWithoutThrowing()
    {
        var xlsxBytes = BuildXlsx(wb =>
        {
            var ws = wb.Worksheets.Add("Sheet1");
            ws.Cell(1, 1).Value = "ProductName";
            ws.Cell(1, 2).Value = "ExpiryDate";
            ws.Cell(1, 3).Value = "Qty";
            ws.Cell(1, 4).Value = "Mrp";

            ws.Cell(2, 1).Value = "Bad Qty Row";
            ws.Cell(2, 2).Value = "not-a-date";
            ws.Cell(2, 3).Value = "XYZ";
            ws.Cell(2, 4).Value = 50;

            ws.Cell(3, 1).Value = "Good Row";
            ws.Cell(3, 2).Value = new DateTime(2029, 1, 31);
            ws.Cell(3, 3).Value = 4;
            ws.Cell(3, 4).Value = "BAD";
        });

        var db = new FakeDocIntelDbContext();
        var importer = new DistributorManifestImporter(db, new AlwaysEnabledModuleToggleService(), new FakeTimeProvider(FixedUtc));

        var result = await importer.ImportManifestAsync(new DistributorManifestImportRequest(
            CsvBytes: xlsxBytes,
            OriginalFileName: "bad_rows.xlsx",
            SupplierCode: "SUP-X2",
            InvoiceNumber: "PINV-0011-2026/27",
            InvoiceDate: new DateOnly(2026, 12, 29),
            UploadedBy: "owner"));

        Assert.Equal(1, result.ValidLineCount);
        Assert.Contains(result.Warnings, w => w.Code == "WARN_INVALID_EXPIRY");
        Assert.Contains(result.Warnings, w => w.Code == "WARN_INVALID_QTY");
        Assert.Contains(result.Warnings, w => w.Code == "WARN_INVALID_DECIMAL" && w.Field == "Mrp");
    }

    [Fact]
    public async Task ImportManifestAsync_ReuploadingSameXlsx_ReturnsDuplicateWithoutCreatingSecondProposal()
    {
        var xlsxBytes = BuildXlsx(wb =>
        {
            var ws = wb.Worksheets.Add("Sheet1");
            ws.Cell(1, 1).Value = "ProductName";
            ws.Cell(1, 2).Value = "Qty";
            ws.Cell(2, 1).Value = "Dolo 650";
            ws.Cell(2, 2).Value = 10;
        });

        var db = new FakeDocIntelDbContext();
        var importer = new DistributorManifestImporter(db, new AlwaysEnabledModuleToggleService(), new FakeTimeProvider(FixedUtc));
        var req = new DistributorManifestImportRequest(xlsxBytes, "bill.xlsx", "SUP-X1", "INV-200", new DateOnly(2026, 12, 29), "owner");

        var first = await importer.ImportManifestAsync(req);
        var second = await importer.ImportManifestAsync(req);

        Assert.False(first.IsDuplicate);
        Assert.True(second.IsDuplicate);
        Assert.Equal(first.BusinessDuplicateKey, second.BusinessDuplicateKey);
        Assert.Equal(first.DocumentId, second.DocumentId);
        Assert.Single(db.DocumentList);
        Assert.Single(db.ProposalList);
    }

    [Theory]
    [InlineData("manifest.txt")]
    [InlineData("manifest.xls")]
    [InlineData("manifest.pdf")]
    public async Task ImportManifestAsync_UnsupportedExtension_ThrowsInvalidOperationException(string fileName)
    {
        var db = new FakeDocIntelDbContext();
        var importer = new DistributorManifestImporter(db, new AlwaysEnabledModuleToggleService(), new FakeTimeProvider(FixedUtc));
        var req = new DistributorManifestImportRequest([1, 2, 3], fileName, "SUP-X1", "INV-300", new DateOnly(2026, 12, 29), "owner");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => importer.ImportManifestAsync(req));
        Assert.Contains(".csv and .xlsx", ex.Message);
    }

    private static byte[] BuildXlsx(Action<XLWorkbook> build)
    {
        using var wb = new XLWorkbook();
        build(wb);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class AlwaysEnabledModuleToggleService : IModuleToggleService
    {
        public Task<IReadOnlyList<ModuleToggle>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModuleToggle>>([]);
        public Task<ModuleToggle?> GetByKeyAsync(string moduleKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<ModuleToggle?>(null);
        public Task<bool> IsEnabledAsync(string moduleKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
        public Task EnsureEnabledAsync(string moduleKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeDocIntelDbContext : IDocIntelDbContext
    {
        public List<DocIntelDocument> DocumentList { get; } = [];
        public List<OcrRun> OcrRunList { get; } = [];
        public List<DocumentProposal> ProposalList { get; } = [];

        public DbSet<DocIntelDocument> Documents => new AsyncDbSet<DocIntelDocument>(DocumentList);
        public DbSet<OcrRun> OcrRuns => new AsyncDbSet<OcrRun>(OcrRunList);
        public DbSet<OcrTextBlock> OcrTextBlocks => new AsyncDbSet<OcrTextBlock>([]);
        public DbSet<DocumentProposal> DocumentProposals => new AsyncDbSet<DocumentProposal>(ProposalList);
        public DbSet<FieldCorrection> FieldCorrections => new AsyncDbSet<FieldCorrection>([]);
        public DbSet<EvidenceManifest> EvidenceManifests => new AsyncDbSet<EvidenceManifest>([]);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class AsyncDbSet<T> : DbSet<T>, IQueryable<T>, IAsyncEnumerable<T>
        where T : class
    {
        private readonly List<T> _data;
        private readonly IQueryable<T> _queryable;

        public AsyncDbSet(List<T> data)
        {
            _data = data;
            _queryable = data.AsQueryable();
        }

        public override Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => throw new NotSupportedException();
        public override Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<T> Add(T entity)
        {
            _data.Add(entity);
            return null!;
        }

        public Type ElementType => _queryable.ElementType;
        public Expression Expression => _queryable.Expression;
        public IQueryProvider Provider => new AsyncQueryProvider<T>(_queryable.Provider);
        public IEnumerator<T> GetEnumerator() => _data.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _data.GetEnumerator();
        public override IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(_data.GetEnumerator());
    }

    private sealed class AsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => new AsyncEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new AsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);
        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var exec = typeof(IQueryProvider).GetMethods()
                .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod && m.GetParameters().Length == 1)
                .MakeGenericMethod(resultType)
                .Invoke(inner, [expression]);

            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, [exec])!;
        }
    }

    private sealed class AsyncEnumerable<T>(Expression expression) : EnumerableQuery<T>(expression), IAsyncEnumerable<T>, IQueryable<T>
    {
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new AsyncQueryProvider<T>(this);
    }

    private sealed class AsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;
        public ValueTask<bool> MoveNextAsync() => new(inner.MoveNext());
        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
