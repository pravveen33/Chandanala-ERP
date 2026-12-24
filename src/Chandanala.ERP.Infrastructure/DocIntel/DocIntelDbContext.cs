using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.DocIntel;

public sealed class DocIntelDbContext : DbContext, IDocIntelDbContext
{
    public DocIntelDbContext(DbContextOptions<DocIntelDbContext> options)
        : base(options)
    {
    }

    public DbSet<DocIntelDocument> Documents => Set<DocIntelDocument>();

    public DbSet<OcrRun> OcrRuns => Set<OcrRun>();

    public DbSet<OcrTextBlock> OcrTextBlocks => Set<OcrTextBlock>();

    public DbSet<DocumentProposal> DocumentProposals => Set<DocumentProposal>();

    public DbSet<FieldCorrection> FieldCorrections => Set<FieldCorrection>();

    public DbSet<EvidenceManifest> EvidenceManifests => Set<EvidenceManifest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(DocIntelDbContext).Assembly,
            type => type.Namespace?.Contains(".DocIntel.Configurations") == true);
    }
}
