using Chandanala.ERP.Application.Administration.UserManagement;
using Chandanala.ERP.Application.AiFabric;
using Chandanala.ERP.Application.Common.Behaviors;
using Chandanala.ERP.Application.Compliance.Dispensing;
using Chandanala.ERP.Application.Compliance.Gst;
using Chandanala.ERP.Application.Compliance.Registers;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Application.Core.Organization;
using Chandanala.ERP.Application.Core.Printing;
using Chandanala.ERP.Application.DocIntel.Mappers;
using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Application.Finance.Ledgers;
using Chandanala.ERP.Application.Finance.Notes;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Application.Finance.Settlements;
using Chandanala.ERP.Application.Customers.Commands.CreateCustomer;
using Chandanala.ERP.Application.Inventory.Services;
using Chandanala.ERP.Application.Manufacturers.CommandHandlers;
using Chandanala.ERP.Application.Manufacturers.QueryHandlers;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Application.Medicines.CommandHandlers;
using Chandanala.ERP.Application.Medicines.QueryHandlers;
using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Application.Operations.StockAdjustments;
using Chandanala.ERP.Application.Reporting;
using Chandanala.ERP.Application.Returns;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
namespace Chandanala.ERP.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        services.AddScoped<GetMedicinesQueryHandler>();
        services.AddScoped<GetMedicineByIdQueryHandler>();
        services.AddScoped<SearchMedicineQueryHandler>();
        services.TryAddScoped<IMedicineAutoFillProvider, LocalCatalogMedicineAutoFillProvider>();
        services.AddScoped<CreateMedicineCommandHandler>();
        services.AddScoped<UpdateMedicineCommandHandler>();
        services.AddScoped<DeleteMedicineCommandHandler>();
        services.AddScoped<GetManufacturersQueryHandler>();
        services.AddScoped<GetManufacturerByIdQueryHandler>();
        services.AddScoped<CreateManufacturerCommandHandler>();
        services.AddScoped<UpdateManufacturerCommandHandler>();
        services.AddScoped<DeactivateManufacturerCommandHandler>();
        services.AddScoped<GetUsersAndRoleMatrixHandler>();
        services.AddScoped<SaveUserHandler>();
        services.AddScoped<AssignUserRolesHandler>();
        services.AddScoped<SetUserActiveStateHandler>();
        services.AddScoped<IExpensePostingService, ExpensePostingService>();
        services.AddScoped<ISalePostingService, SalePostingService>();
        services.AddScoped<IPurchasePostingService, PurchasePostingService>();
        services.AddScoped<ISalaryJournalDraftService, SalaryJournalDraftService>();
        services.AddScoped<IFinanceReportService, FinanceReportService>();
        services.AddScoped<ITallySalesVoucherXmlExporter, TallySalesVoucherXmlExporter>();
        services.AddScoped<IPartyLedgerService, PartyLedgerService>();
        services.AddScoped<ISettlementPostingService, SettlementPostingService>();
        services.AddScoped<INotePostingService, NotePostingService>();
        services.AddScoped<IStockAdjustmentService, StockAdjustmentService>();
        services.AddScoped<IB2BPricingCalculator, B2BPricingCalculator>();
        services.AddScoped<IWholesaleCreditEvaluator, WholesaleCreditEvaluator>();
        services.AddScoped<WholesaleOrderDraftPricingService>();
        services.AddScoped<IWholesaleDraftOrderService, WholesaleDraftOrderService>();
        services.AddScoped<ISalesStatementQueryService, SalesStatementQueryService>();
        services.AddScoped<IReturnOrchestrationService, ReturnOrchestrationService>();
        services.AddScoped<IDocumentIngestionService, DocumentIngestionService>();
        services.AddScoped<IDistributorManifestImporter, DistributorManifestImporter>();
        services.AddScoped<IDocumentProposalHandoffService, DocumentProposalHandoffService>();
        services.AddScoped<IDispensingValidationService, DispensingValidationService>();
        services.AddScoped<IStatutoryRegisterWriter, StatutoryRegisterWriter>();
        services.AddScoped<IStatutoryRegisterQueryService, StatutoryRegisterQueryService>();
        services.AddScoped<IScheduleRegisterExporter, ScheduleRegisterExporter>();
        services.AddScoped<IGstr1Exporter, Gstr1Exporter>();
        services.AddScoped<IModuleToggleService, ModuleToggleService>();
        services.AddScoped<IOrganizationProfileService, OrganizationProfileService>();
        services.AddScoped<IPrintConfigurationService, PrintConfigurationService>();
        services.AddScoped<ExpenseProposalMapper>();
        services.AddScoped<CommitmentProposalMapper>();
        services.AddScoped<ITokenBudgetGuard, TokenBudgetGuard>();
        services.AddScoped<IAiUsageRecorder, AiUsageRecorder>();
        services.AddScoped<IPromptPrefixBuilder, PromptPrefixBuilder>();
        services.TryAddSingleton<IMdmIngestionStateStore, InMemoryMdmIngestionStateStore>();
        services.AddScoped<IRaintechIngestionPipeline, RaintechIngestionPipeline>();
        services.AddScoped<IErpMergeDryRunService, ErpMergeDryRunService>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<INearExpiryReturnDraftService, NearExpiryReturnDraftService>();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateCustomerCommand>());
        services.AddScoped<
            IValidator<CreateCustomerCommand>,
            CreateCustomerCommandValidator>();
        services.AddTransient(
            typeof(IPipelineBehavior<,>),
            typeof(ValidationBehavior<,>));
        return services;
    }
}
