using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.DocIntel;

public interface IDocIntelDbContext
{
    DbSet<DocIntelDocument> Documents { get; }

    DbSet<OcrRun> OcrRuns { get; }

    DbSet<OcrTextBlock> OcrTextBlocks { get; }

    DbSet<DocumentProposal> DocumentProposals { get; }

    DbSet<FieldCorrection> FieldCorrections { get; }

    DbSet<EvidenceManifest> EvidenceManifests { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
