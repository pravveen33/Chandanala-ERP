using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests.Persistence;

public sealed class InvoiceNumberGeneratorTests
{
    private static IModel BuildOperationsModel()
    {
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=postgres;Password=unused")
            .Options;

        using var db = new OperationsDbContext(options);
        return db.Model;
    }

    [Fact]
    public void InvoiceSequence_Model_MapsToInvoiceSequences_WithoutIsDeletedColumn()
    {
        var model = BuildOperationsModel();
        var entityType = model.FindEntityType(typeof(InvoiceSequence));

        Assert.NotNull(entityType);
        Assert.Equal("invoice_sequences", entityType!.GetTableName());
        Assert.Equal("operations", entityType.GetSchema());
        Assert.Null(entityType.FindProperty("IsDeleted"));
        Assert.NotNull(entityType.FindProperty("CreatedUtc"));
        Assert.NotNull(entityType.FindProperty("LastModifiedUtc"));
    }

    [Fact]
    public void InvoiceSequence_AllocateNext_IncrementsSequentially()
    {
        var sequence = InvoiceSequence.Create("INV", "20270101");

        var first = sequence.AllocateNext();
        var second = sequence.AllocateNext();

        Assert.Equal("INV-20270101-0001", first);
        Assert.Equal("INV-20270101-0002", second);
    }
}
