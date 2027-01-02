using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Application.DocIntel.Suppliers;
using Chandanala.ERP.Application.DocIntel.Validation;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Procurement.Entities;
using Chandanala.ERP.Infrastructure.DocIntel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chandanala.ERP.Infrastructure.Persistence.DocIntel;

public interface ICreateAndLinkSupplierStore
{
    Task<SupplierLookupItem?> FindByGstinAsync(string normalizedGstin, CancellationToken ct = default);

    Task<SupplierLookupItem?> FindByIdAsync(Guid supplierId, CancellationToken ct = default);

    Task<IReadOnlyList<SupplierLookupItem>> SearchAsync(string? query, CancellationToken ct = default);

    Task<(bool ProposalFound, Guid SupplierId, string SupplierCode)> CreateSupplierLinkAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        string supplierName,
        string normalizedGstin,
        string? drugLicenseNo,
        string? phone,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default);

    Task<(bool ProposalFound, SupplierLookupItem? Supplier)> LinkExistingAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        Guid existingSupplierId,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default);
}

public sealed class CreateAndLinkSupplierCommandHandler : ICreateAndLinkSupplierService
{
    public const string AuditModuleName = "DocIntel.SupplierLink";

    private readonly ITenantContext _tenantContext;
    private readonly ISupplierLinkActorAccessor _actorAccessor;
    private readonly ICreateAndLinkSupplierStore _store;
    private readonly TimeProvider _timeProvider;

    public CreateAndLinkSupplierCommandHandler(
        ITenantContext tenantContext,
        ISupplierLinkActorAccessor actorAccessor,
        ICreateAndLinkSupplierStore store,
        TimeProvider timeProvider)
    {
        _tenantContext = tenantContext ?? throw new ArgumentNullException(nameof(tenantContext));
        _actorAccessor = actorAccessor ?? throw new ArgumentNullException(nameof(actorAccessor));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<CreateAndLinkSupplierResult> ExecuteAsync(
        CreateAndLinkSupplierCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actor = await _actorAccessor.GetCurrentActorAsync(ct).ConfigureAwait(false);
        if (!CreateAndLinkSupplierAuthorization.CanCreateOrLink(actor.Role))
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.Forbidden, null, null, null, null, null,
                "Only Admin or Pharmacist roles can create and link suppliers.");
        }

        var tenantId = _tenantContext.CurrentTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.Forbidden, null, null, null, null, null,
                "Authenticated tenant context is required.");
        }

        if (command.ProposalId == Guid.Empty)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.ValidationFailed, null, null, null, null, null,
                "ProposalId is required.");
        }

        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.ValidationFailed, null, null, null, null, null,
                "Supplier name is required.");
        }

        var gstinCheck = GstinValidator.Validate(command.Gstin);
        if (!gstinCheck.IsValid)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.ValidationFailed,
                null,
                null,
                null,
                gstinCheck.NormalizedGstin,
                gstinCheck.StateCode,
                gstinCheck.Error);
        }

        var normalizedDrugLicense = NullIfBlank(command.DrugLicenseNo);
        var normalizedPhone = NullIfBlank(command.Phone);

        var duplicate = await _store.FindByGstinAsync(gstinCheck.NormalizedGstin, ct).ConfigureAwait(false);
        if (duplicate is not null)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.DuplicateGstinConflict,
                duplicate.Id,
                duplicate.SupplierCode,
                duplicate.SupplierName,
                gstinCheck.NormalizedGstin,
                gstinCheck.StateCode,
                $"Supplier '{duplicate.SupplierName}' ({duplicate.SupplierCode}) already exists with GSTIN {gstinCheck.NormalizedGstin}. Use 'Link Existing'.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var (proposalFound, supplierId, supplierCode) = await _store.CreateSupplierLinkAndAuditAsync(
            tenantId.Value,
            command.ProposalId,
            command.Name.Trim(),
            gstinCheck.NormalizedGstin,
            normalizedDrugLicense,
            normalizedPhone,
            actor,
            nowUtc,
            ct).ConfigureAwait(false);

        if (!proposalFound)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.NotFound, null, null, null,
                gstinCheck.NormalizedGstin, gstinCheck.StateCode,
                "Document proposal was not found.");
        }

        return new CreateAndLinkSupplierResult(
            CreateAndLinkSupplierStatus.CreatedAndLinked,
            supplierId,
            supplierCode,
            command.Name.Trim(),
            gstinCheck.NormalizedGstin,
            gstinCheck.StateCode,
            $"Supplier '{command.Name.Trim()}' ({supplierCode}) created and linked.");
    }

    public async Task<CreateAndLinkSupplierResult> LinkExistingAsync(
        Guid proposalId,
        Guid existingSupplierId,
        CancellationToken ct = default)
    {
        var actor = await _actorAccessor.GetCurrentActorAsync(ct).ConfigureAwait(false);
        if (!CreateAndLinkSupplierAuthorization.CanCreateOrLink(actor.Role))
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.Forbidden, null, null, null, null, null,
                "Only Admin or Pharmacist roles can link suppliers.");
        }

        var tenantId = _tenantContext.CurrentTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.Forbidden, null, null, null, null, null,
                "Authenticated tenant context is required.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var (proposalFound, supplier) = await _store.LinkExistingAndAuditAsync(
            tenantId.Value, proposalId, existingSupplierId, actor, nowUtc, ct).ConfigureAwait(false);

        if (supplier is null)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.NotFound, null, null, null, null, null,
                "Existing supplier was not found.");
        }

        if (!proposalFound)
        {
            return new CreateAndLinkSupplierResult(
                CreateAndLinkSupplierStatus.NotFound, null, null, null, null, null,
                "Document proposal was not found.");
        }

        return new CreateAndLinkSupplierResult(
            CreateAndLinkSupplierStatus.CreatedAndLinked,
            supplier.Id,
            supplier.SupplierCode,
            supplier.SupplierName,
            supplier.Gstin,
            supplier.Gstin is { Length: >= 2 } ? supplier.Gstin[..2] : null,
            $"Linked existing supplier '{supplier.SupplierName}' ({supplier.SupplierCode}).");
    }

    public Task<IReadOnlyList<SupplierLookupItem>> SearchExistingSuppliersAsync(
        string? query,
        CancellationToken ct = default) => _store.SearchAsync(query, ct);

    public static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string MergeSupplierLinkIntoPayload(
        string existingPayloadJson,
        Guid supplierId,
        string supplierName,
        string? gstin)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(existingPayloadJson) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            root = new JsonObject();
        }

        root["matchedSupplierId"] = supplierId.ToString("D");
        root["supplierName"] = supplierName;
        if (!string.IsNullOrWhiteSpace(gstin))
        {
            root["supplierGstin"] = gstin;
        }

        return root.ToJsonString();
    }
}

public sealed class EfCreateAndLinkSupplierStore : ICreateAndLinkSupplierStore
{
    private readonly ProcurementDbContext _procurementDb;
    private readonly DocIntelDbContext _docIntelDb;
    private readonly IDbContextFactory<CoreDbContext> _coreDbFactory;

    public EfCreateAndLinkSupplierStore(
        ProcurementDbContext procurementDb,
        DocIntelDbContext docIntelDb,
        IDbContextFactory<CoreDbContext> coreDbFactory)
    {
        _procurementDb = procurementDb ?? throw new ArgumentNullException(nameof(procurementDb));
        _docIntelDb = docIntelDb ?? throw new ArgumentNullException(nameof(docIntelDb));
        _coreDbFactory = coreDbFactory ?? throw new ArgumentNullException(nameof(coreDbFactory));
    }

    public async Task<SupplierLookupItem?> FindByGstinAsync(string normalizedGstin, CancellationToken ct = default)
    {
        return await _procurementDb.Suppliers
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.Gstin != null && s.Gstin.ToUpper() == normalizedGstin)
            .Select(s => new SupplierLookupItem(s.Id, s.SupplierCode, s.SupplierName, s.Gstin, s.DrugLicenseNumber, s.MobileNumber))
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<SupplierLookupItem?> FindByIdAsync(Guid supplierId, CancellationToken ct = default)
    {
        return await _procurementDb.Suppliers
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.Id == supplierId)
            .Select(s => new SupplierLookupItem(s.Id, s.SupplierCode, s.SupplierName, s.Gstin, s.DrugLicenseNumber, s.MobileNumber))
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SupplierLookupItem>> SearchAsync(string? query, CancellationToken ct = default)
    {
        var q = _procurementDb.Suppliers.AsNoTracking().Where(s => !s.IsDeleted && s.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(s =>
                s.SupplierName.Contains(term) ||
                s.SupplierCode.Contains(term) ||
                (s.Gstin != null && s.Gstin.Contains(term)));
        }

        return await q
            .OrderBy(s => s.SupplierName)
            .Take(25)
            .Select(s => new SupplierLookupItem(s.Id, s.SupplierCode, s.SupplierName, s.Gstin, s.DrugLicenseNumber, s.MobileNumber))
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<(bool ProposalFound, Guid SupplierId, string SupplierCode)> CreateSupplierLinkAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        string supplierName,
        string normalizedGstin,
        string? drugLicenseNo,
        string? phone,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var connection = _procurementDb.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await _procurementDb.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
        }

        await using var tx = await _procurementDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            _docIntelDb.Database.SetDbConnection(connection);
            await _docIntelDb.Database.UseTransactionAsync(tx.GetDbTransaction(), ct).ConfigureAwait(false);
            coreDb.Database.SetDbConnection(connection);
            await coreDb.Database.UseTransactionAsync(tx.GetDbTransaction(), ct).ConfigureAwait(false);

            var proposal = await _docIntelDb.DocumentProposals.FirstOrDefaultAsync(p => p.Id == proposalId, ct).ConfigureAwait(false);
            if (proposal is null)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return (false, Guid.Empty, string.Empty);
            }

            var supplierCode = $"SUP-OCR-{Guid.NewGuid():N}"[..16].ToUpperInvariant();
            var supplier = Supplier.Create(
                supplierCode: supplierCode,
                supplierName: supplierName,
                gstin: normalizedGstin,
                drugLicenseNumber: drugLicenseNo,
                mobileNumber: phone);

            _procurementDb.Suppliers.Add(supplier);
            await _procurementDb.SaveChangesAsync(ct).ConfigureAwait(false);

            proposal.UpdateProposedPayloadJson(
                CreateAndLinkSupplierCommandHandler.MergeSupplierLinkIntoPayload(
                    proposal.ProposedPayloadJson, supplier.Id, supplier.SupplierName, normalizedGstin));
            await _docIntelDb.SaveChangesAsync(ct).ConfigureAwait(false);

            coreDb.AuditLogs.Add(AuditLog.Create(
                module: CreateAndLinkSupplierCommandHandler.AuditModuleName,
                entityName: nameof(Supplier),
                entityId: supplier.Id.ToString("D"),
                action: AuditActions.Create,
                details: $"TenantId={tenantId:D}; ActorUserId={actor.UserId?.ToString("D") ?? "unknown"}; Entity=Supplier; NewSupplierId={supplier.Id:D}; ProposalId={proposalId:D}; OccurredAtUtc={utcNow:O}"));
            await coreDb.SaveChangesAsync(ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
            return (true, supplier.Id, supplier.SupplierCode);
        }
        catch
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            throw;
        }
        finally
        {
            await _docIntelDb.Database.UseTransactionAsync(null, ct).ConfigureAwait(false);
            await coreDb.Database.UseTransactionAsync(null, ct).ConfigureAwait(false);
            if (openedHere)
            {
                await _procurementDb.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    public async Task<(bool ProposalFound, SupplierLookupItem? Supplier)> LinkExistingAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        Guid existingSupplierId,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        var supplier = await FindByIdAsync(existingSupplierId, ct).ConfigureAwait(false);
        if (supplier is null)
        {
            return (false, null);
        }

        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var connection = _docIntelDb.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await _docIntelDb.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
        }

        await using var tx = await _docIntelDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            coreDb.Database.SetDbConnection(connection);
            await coreDb.Database.UseTransactionAsync(tx.GetDbTransaction(), ct).ConfigureAwait(false);

            var proposal = await _docIntelDb.DocumentProposals.FirstOrDefaultAsync(p => p.Id == proposalId, ct).ConfigureAwait(false);
            if (proposal is null)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return (false, supplier);
            }

            proposal.UpdateProposedPayloadJson(
                CreateAndLinkSupplierCommandHandler.MergeSupplierLinkIntoPayload(
                    proposal.ProposedPayloadJson, supplier.Id, supplier.SupplierName, supplier.Gstin));
            await _docIntelDb.SaveChangesAsync(ct).ConfigureAwait(false);

            coreDb.AuditLogs.Add(AuditLog.Create(
                module: CreateAndLinkSupplierCommandHandler.AuditModuleName,
                entityName: nameof(Supplier),
                entityId: supplier.Id.ToString("D"),
                action: AuditActions.Update,
                details: $"TenantId={tenantId:D}; ActorUserId={actor.UserId?.ToString("D") ?? "unknown"}; Entity=DocumentProposal; LinkedSupplierId={supplier.Id:D}; ProposalId={proposalId:D}; OccurredAtUtc={utcNow:O}"));
            await coreDb.SaveChangesAsync(ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
            return (true, supplier);
        }
        catch
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            throw;
        }
        finally
        {
            await coreDb.Database.UseTransactionAsync(null, ct).ConfigureAwait(false);
            if (openedHere)
            {
                await _docIntelDb.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }
}
