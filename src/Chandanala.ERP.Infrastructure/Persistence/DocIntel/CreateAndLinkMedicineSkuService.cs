using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Application.DocIntel.Medicines;
using Chandanala.ERP.Application.DocIntel.Suppliers;
using Chandanala.ERP.Application.DocIntel.Validation;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Infrastructure.DocIntel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chandanala.ERP.Infrastructure.Persistence.DocIntel;

public static class MedicineClassificationLookup
{
    public const string ScheduleNoneName = "Non-Scheduled (OTC)";
    public const string ScheduleHName = "Schedule H";
    public const string ScheduleH1Name = "Schedule H1";
    public const string ScheduleXName = "Schedule X (NDPS / Restricted)";

    public const string DefaultCategoryName = "General";
    public const string DefaultDosageFormName = "Tablet";
    public const string DefaultPackTypeCode = "STRIP";
    public const string DefaultUomCode = "TAB";
    public const string DefaultStorageConditionName = "Room Temperature (15–25°C)";

    public static string? ResolveScheduleName(string? normalizedSchedule) =>
        normalizedSchedule?.Trim().ToUpperInvariant() switch
        {
            "NONE" => ScheduleNoneName,
            "H" => ScheduleHName,
            "H1" => ScheduleH1Name,
            "X" => ScheduleXName,
            _ => null
        };
}

public sealed record ResolvedMedicineClassification(
    Guid ManufacturerId,
    Guid CategoryId,
    Guid DosageFormId,
    Guid PackTypeId,
    Guid UnitOfMeasureId,
    Guid StorageConditionId,
    Guid MedicineScheduleId);

public sealed record CreateSkuLinkResult(
    bool ProposalFound,
    Guid MedicineId,
    string MedicineCode,
    string? MissingLookupError = null);

public interface ICreateAndLinkMedicineSkuStore
{
    Task<MedicineSkuLookupItem?> FindDuplicateAsync(
        string normalizedName,
        string? normalizedBarcode,
        CancellationToken ct = default);

    Task<MedicineSkuLookupItem?> FindByIdAsync(Guid medicineId, CancellationToken ct = default);

    Task<IReadOnlyList<MedicineSkuLookupItem>> SearchAsync(string? query, CancellationToken ct = default);

    Task<CreateSkuLinkResult> CreateSkuLinkAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        int lineIndex,
        MedicineSkuValidationResult validated,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default);

    Task<(bool ProposalFound, MedicineSkuLookupItem? Medicine)> LinkExistingAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        int lineIndex,
        Guid existingMedicineId,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default);
}

public sealed class CreateAndLinkMedicineSkuCommandHandler : ICreateAndLinkMedicineSkuService
{
    public const string AuditModuleName = "DocIntel.MedicineSkuLink";

    private readonly ITenantContext _tenantContext;
    private readonly ISupplierLinkActorAccessor _actorAccessor;
    private readonly ICreateAndLinkMedicineSkuStore _store;
    private readonly TimeProvider _timeProvider;

    public CreateAndLinkMedicineSkuCommandHandler(
        ITenantContext tenantContext,
        ISupplierLinkActorAccessor actorAccessor,
        ICreateAndLinkMedicineSkuStore store,
        TimeProvider timeProvider)
    {
        _tenantContext = tenantContext ?? throw new ArgumentNullException(nameof(tenantContext));
        _actorAccessor = actorAccessor ?? throw new ArgumentNullException(nameof(actorAccessor));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<CreateAndLinkMedicineSkuResult> ExecuteAsync(
        CreateAndLinkMedicineSkuCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actor = await _actorAccessor.GetCurrentActorAsync(ct).ConfigureAwait(false);
        if (!CreateAndLinkSupplierAuthorization.CanCreateOrLink(actor.Role))
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.Forbidden, null, null, null, null,
                ["Only Admin or Pharmacist roles can create and link medicine SKUs."],
                "Only Admin or Pharmacist roles can create and link medicine SKUs.");
        }

        var tenantId = _tenantContext.CurrentTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.Forbidden, null, null, null, null,
                ["Authenticated tenant context is required."],
                "Authenticated tenant context is required.");
        }

        if (command.ProposalId == Guid.Empty || command.LineIndex < 0)
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.ValidationFailed, null, null, null, null,
                ["Valid ProposalId and LineIndex (>= 0) are required."],
                "Valid ProposalId and LineIndex (>= 0) are required.");
        }

        var validated = MedicineSkuDraftValidator.Validate(new MedicineSkuDraftInput(
            Name: command.Name,
            HsnCode: command.HsnCode,
            GstPercent: command.GstPercent,
            PackSize: command.PackSize,
            Mrp: command.Mrp,
            DrugSchedule: command.DrugSchedule,
            ScheduleConfirmed: command.ScheduleConfirmed,
            Manufacturer: command.Manufacturer,
            GenericName: command.GenericName,
            Barcode: command.Barcode));

        if (!validated.IsValid)
        {
            var summary = string.Join(" ", validated.Errors);
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.ValidationFailed, null, null, null,
                validated.NormalizedSchedule, validated.Errors, summary);
        }

        var duplicate = await _store.FindDuplicateAsync(
            validated.NormalizedName!, validated.NormalizedBarcode, ct).ConfigureAwait(false);

        if (duplicate is not null)
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.DuplicateSkuConflict,
                duplicate.Id,
                duplicate.MedicineCode,
                duplicate.BrandName,
                validated.NormalizedSchedule,
                [],
                $"SKU '{duplicate.BrandName}' ({duplicate.MedicineCode}) already exists. Use 'Link Existing SKU'.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var storeResult = await _store.CreateSkuLinkAndAuditAsync(
            tenantId.Value,
            command.ProposalId,
            command.LineIndex,
            validated,
            actor,
            nowUtc,
            ct).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(storeResult.MissingLookupError))
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.ValidationFailed, null, null, null,
                validated.NormalizedSchedule, [storeResult.MissingLookupError],
                storeResult.MissingLookupError);
        }

        if (!storeResult.ProposalFound)
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.NotFound, null, null, null,
                validated.NormalizedSchedule, ["Document proposal was not found."],
                "Document proposal was not found.");
        }

        return new CreateAndLinkMedicineSkuResult(
            CreateAndLinkMedicineSkuStatus.CreatedAndLinked,
            storeResult.MedicineId,
            storeResult.MedicineCode,
            validated.NormalizedName,
            validated.NormalizedSchedule,
            [],
            $"SKU '{validated.NormalizedName}' ({storeResult.MedicineCode}) created and linked to line {command.LineIndex + 1}.");
    }

    public async Task<CreateAndLinkMedicineSkuResult> LinkExistingAsync(
        Guid proposalId,
        int lineIndex,
        Guid existingMedicineId,
        CancellationToken ct = default)
    {
        var actor = await _actorAccessor.GetCurrentActorAsync(ct).ConfigureAwait(false);
        if (!CreateAndLinkSupplierAuthorization.CanCreateOrLink(actor.Role))
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.Forbidden, null, null, null, null,
                ["Only Admin or Pharmacist roles can link medicine SKUs."],
                "Only Admin or Pharmacist roles can link medicine SKUs.");
        }

        var tenantId = _tenantContext.CurrentTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.Forbidden, null, null, null, null,
                ["Authenticated tenant context is required."],
                "Authenticated tenant context is required.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var (proposalFound, med) = await _store.LinkExistingAndAuditAsync(
            tenantId.Value, proposalId, lineIndex, existingMedicineId, actor, nowUtc, ct).ConfigureAwait(false);

        if (med is null)
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.NotFound, null, null, null, null,
                ["Existing SKU was not found."], "Existing SKU was not found.");
        }

        if (!proposalFound)
        {
            return new CreateAndLinkMedicineSkuResult(
                CreateAndLinkMedicineSkuStatus.NotFound, null, null, null, null,
                ["Document proposal was not found."], "Document proposal was not found.");
        }

        return new CreateAndLinkMedicineSkuResult(
            CreateAndLinkMedicineSkuStatus.CreatedAndLinked,
            med.Id, med.MedicineCode, med.BrandName, null, [],
            $"Linked existing SKU '{med.BrandName}' ({med.MedicineCode}) to line {lineIndex + 1}.");
    }

    public Task<IReadOnlyList<MedicineSkuLookupItem>> SearchExistingAsync(
        string? query,
        CancellationToken ct = default) => _store.SearchAsync(query, ct);

    public static string MergeLineMedicineLinkIntoPayload(
        string existingPayloadJson,
        int lineIndex,
        Guid medicineId,
        string medicineName,
        string? drugSchedule)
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

        if (root["lines"] is not JsonArray lines)
        {
            lines = new JsonArray();
            root["lines"] = lines;
        }

        while (lines.Count <= lineIndex)
        {
            lines.Add(new JsonObject());
        }

        var lineObj = lines[lineIndex] as JsonObject ?? new JsonObject();
        lineObj["matchedMedicineId"] = medicineId.ToString("D");
        lineObj["matchedMedicineName"] = medicineName;
        if (!string.IsNullOrWhiteSpace(drugSchedule))
        {
            lineObj["drugSchedule"] = drugSchedule;
        }

        lines[lineIndex] = lineObj;
        return root.ToJsonString();
    }
}

public sealed class EfCreateAndLinkMedicineSkuStore : ICreateAndLinkMedicineSkuStore
{
    private readonly CatalogDbContext _catalogDb;
    private readonly DocIntelDbContext _docIntelDb;
    private readonly IDbContextFactory<CoreDbContext> _coreDbFactory;

    public EfCreateAndLinkMedicineSkuStore(
        CatalogDbContext catalogDb,
        DocIntelDbContext docIntelDb,
        IDbContextFactory<CoreDbContext> coreDbFactory)
    {
        _catalogDb = catalogDb ?? throw new ArgumentNullException(nameof(catalogDb));
        _docIntelDb = docIntelDb ?? throw new ArgumentNullException(nameof(docIntelDb));
        _coreDbFactory = coreDbFactory ?? throw new ArgumentNullException(nameof(coreDbFactory));
    }

    public async Task<MedicineSkuLookupItem?> FindDuplicateAsync(
        string normalizedName,
        string? normalizedBarcode,
        CancellationToken ct = default)
    {
        var nameUpper = normalizedName.ToUpperInvariant();
        return await _catalogDb.Medicines
            .AsNoTracking()
            .Where(m =>
                m.BrandName.ToUpper() == nameUpper ||
                (normalizedBarcode != null && m.Barcode == normalizedBarcode))
            .Select(m => new MedicineSkuLookupItem(m.Id, m.MedicineCode, m.BrandName, m.HsnCode, m.GstPercent, m.Barcode))
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<MedicineSkuLookupItem?> FindByIdAsync(Guid medicineId, CancellationToken ct = default)
    {
        return await _catalogDb.Medicines
            .AsNoTracking()
            .Where(m => m.Id == medicineId)
            .Select(m => new MedicineSkuLookupItem(m.Id, m.MedicineCode, m.BrandName, m.HsnCode, m.GstPercent, m.Barcode))
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MedicineSkuLookupItem>> SearchAsync(string? query, CancellationToken ct = default)
    {
        var q = _catalogDb.Medicines.AsNoTracking().Where(m => m.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(m =>
                m.BrandName.Contains(term) ||
                m.MedicineCode.Contains(term) ||
                (m.HsnCode != null && m.HsnCode.Contains(term)));
        }

        return await q
            .OrderBy(m => m.BrandName)
            .Take(25)
            .Select(m => new MedicineSkuLookupItem(m.Id, m.MedicineCode, m.BrandName, m.HsnCode, m.GstPercent, m.Barcode))
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<CreateSkuLinkResult> CreateSkuLinkAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        int lineIndex,
        MedicineSkuValidationResult validated,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        var (classification, lookupError) = await ResolveClassificationAsync(
            validated.NormalizedSchedule, validated.NormalizedManufacturer, ct).ConfigureAwait(false);
        if (classification is null)
        {
            return new CreateSkuLinkResult(false, Guid.Empty, string.Empty, lookupError);
        }

        await using var coreDb = await _coreDbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var connection = _catalogDb.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await _catalogDb.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
        }

        await using var tx = await _catalogDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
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
                return new CreateSkuLinkResult(false, Guid.Empty, string.Empty);
            }

            var code = $"MED-OCR-{Guid.NewGuid():N}"[..16].ToUpperInvariant();
            var medicine = Medicine.Create(
                medicineCode: code,
                brandName: validated.NormalizedName!,
                genericName: validated.NormalizedGenericName ?? validated.NormalizedName!);

            medicine.UpdateClassification(
                manufacturerId: classification.ManufacturerId,
                categoryId: classification.CategoryId,
                dosageFormId: classification.DosageFormId,
                packTypeId: classification.PackTypeId,
                packSizeId: null,
                unitOfMeasureId: classification.UnitOfMeasureId,
                storageConditionId: classification.StorageConditionId,
                medicineScheduleId: classification.MedicineScheduleId);

            medicine.UpdateDetails(
                genericName: validated.NormalizedGenericName ?? validated.NormalizedName!,
                hsnCode: validated.NormalizedHsnCode,
                gstPercent: validated.GstPercent,
                remarks: $"Created via OCR review (Schedule={validated.NormalizedSchedule}, PackSize={validated.PackSize})",
                requiresPrescription: validated.NormalizedSchedule is "H" or "H1" or "X");

            if (!string.IsNullOrWhiteSpace(validated.NormalizedBarcode))
            {
                medicine.ChangeBarcode(validated.NormalizedBarcode);
            }

            _catalogDb.Medicines.Add(medicine);
            await _catalogDb.SaveChangesAsync(ct).ConfigureAwait(false);

            proposal.UpdateProposedPayloadJson(
                CreateAndLinkMedicineSkuCommandHandler.MergeLineMedicineLinkIntoPayload(
                    proposal.ProposedPayloadJson, lineIndex, medicine.Id, medicine.BrandName, validated.NormalizedSchedule));
            await _docIntelDb.SaveChangesAsync(ct).ConfigureAwait(false);

            coreDb.AuditLogs.Add(AuditLog.Create(
                module: CreateAndLinkMedicineSkuCommandHandler.AuditModuleName,
                entityName: nameof(Medicine),
                entityId: medicine.Id.ToString("D"),
                action: AuditActions.Create,
                details: $"TenantId={tenantId:D}; ActorUserId={actor.UserId?.ToString("D") ?? "unknown"}; Entity=Medicine; NewMedicineId={medicine.Id:D}; ProposalId={proposalId:D}; LineIndex={lineIndex}; DrugSchedule={validated.NormalizedSchedule}; OccurredAtUtc={utcNow:O}"));
            await coreDb.SaveChangesAsync(ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
            return new CreateSkuLinkResult(true, medicine.Id, medicine.MedicineCode);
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
                await _catalogDb.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<(ResolvedMedicineClassification? Classification, string? Error)> ResolveClassificationAsync(
        string? normalizedSchedule,
        string? manufacturerName,
        CancellationToken ct)
    {
        var scheduleName = MedicineClassificationLookup.ResolveScheduleName(normalizedSchedule);
        if (scheduleName is null)
        {
            return (null, $"Unsupported DrugSchedule '{normalizedSchedule}'. Allowed: None, H, H1, X.");
        }

        var missing = new List<string>();

        var scheduleId = await _catalogDb.MedicineSchedules.AsNoTracking()
            .Where(s => s.Name == scheduleName)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (!scheduleId.HasValue) missing.Add($"MedicineSchedule '{scheduleName}'");

        var categoryId = await _catalogDb.Categories.AsNoTracking()
            .Where(c => c.Name == MedicineClassificationLookup.DefaultCategoryName || c.Name == "Pharma")
            .OrderBy(c => c.Name == MedicineClassificationLookup.DefaultCategoryName ? 0 : 1)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (!categoryId.HasValue) missing.Add($"Category '{MedicineClassificationLookup.DefaultCategoryName}'");

        var dosageFormId = await _catalogDb.DosageForms.AsNoTracking()
            .Where(d => d.Name == MedicineClassificationLookup.DefaultDosageFormName)
            .Select(d => (Guid?)d.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (!dosageFormId.HasValue) missing.Add($"DosageForm '{MedicineClassificationLookup.DefaultDosageFormName}'");

        var packTypeId = await _catalogDb.PackTypes.AsNoTracking()
            .Where(p => p.Code == MedicineClassificationLookup.DefaultPackTypeCode)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (!packTypeId.HasValue) missing.Add($"PackType '{MedicineClassificationLookup.DefaultPackTypeCode}'");

        var uomId = await _catalogDb.UnitOfMeasures.AsNoTracking()
            .Where(u => u.Code == MedicineClassificationLookup.DefaultUomCode || u.Code == "UNIT")
            .OrderBy(u => u.Code == MedicineClassificationLookup.DefaultUomCode ? 0 : 1)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (!uomId.HasValue) missing.Add($"UnitOfMeasure '{MedicineClassificationLookup.DefaultUomCode}'");

        var storageId = await _catalogDb.StorageConditions.AsNoTracking()
            .Where(s => s.Name == MedicineClassificationLookup.DefaultStorageConditionName || s.Name == "Cool & Dry Place (< 25°C)")
            .OrderBy(s => s.Name == MedicineClassificationLookup.DefaultStorageConditionName ? 0 : 1)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (!storageId.HasValue) missing.Add($"StorageCondition '{MedicineClassificationLookup.DefaultStorageConditionName}'");

        Guid? manufacturerId = null;
        if (!string.IsNullOrWhiteSpace(manufacturerName))
        {
            var mfgUpper = manufacturerName.Trim().ToUpperInvariant();
            manufacturerId = await _catalogDb.Manufacturers.AsNoTracking()
                .Where(m => m.Name.ToUpper() == mfgUpper)
                .Select(m => (Guid?)m.Id)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (!manufacturerId.HasValue) missing.Add($"Manufacturer '{manufacturerName.Trim()}' (create it in Master Data first)");
        }
        else
        {
            missing.Add("Manufacturer (select or enter an existing manufacturer from Master Data)");
        }

        if (missing.Count > 0)
        {
            return (null, $"Missing required catalog lookup(s): {string.Join("; ", missing)}.");
        }

        return (new ResolvedMedicineClassification(
            ManufacturerId: manufacturerId!.Value,
            CategoryId: categoryId!.Value,
            DosageFormId: dosageFormId!.Value,
            PackTypeId: packTypeId!.Value,
            UnitOfMeasureId: uomId!.Value,
            StorageConditionId: storageId!.Value,
            MedicineScheduleId: scheduleId!.Value), null);
    }

    public async Task<(bool ProposalFound, MedicineSkuLookupItem? Medicine)> LinkExistingAndAuditAsync(
        Guid tenantId,
        Guid proposalId,
        int lineIndex,
        Guid existingMedicineId,
        SupplierActorContext actor,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        var med = await FindByIdAsync(existingMedicineId, ct).ConfigureAwait(false);
        if (med is null)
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
                return (false, med);
            }

            proposal.UpdateProposedPayloadJson(
                CreateAndLinkMedicineSkuCommandHandler.MergeLineMedicineLinkIntoPayload(
                    proposal.ProposedPayloadJson, lineIndex, med.Id, med.BrandName, null));
            await _docIntelDb.SaveChangesAsync(ct).ConfigureAwait(false);

            coreDb.AuditLogs.Add(AuditLog.Create(
                module: CreateAndLinkMedicineSkuCommandHandler.AuditModuleName,
                entityName: nameof(Medicine),
                entityId: med.Id.ToString("D"),
                action: AuditActions.Update,
                details: $"TenantId={tenantId:D}; ActorUserId={actor.UserId?.ToString("D") ?? "unknown"}; Entity=DocumentProposalLine; LinkedMedicineId={med.Id:D}; ProposalId={proposalId:D}; LineIndex={lineIndex}; OccurredAtUtc={utcNow:O}"));
            await coreDb.SaveChangesAsync(ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
            return (true, med);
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
