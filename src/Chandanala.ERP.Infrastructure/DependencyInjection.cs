using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Application.Common.Interfaces;
using Chandanala.ERP.Application.Common.Interfaces.Persistence;
using Chandanala.ERP.Application.Compliance.Gst;
using Chandanala.ERP.Application.Core.Settings;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Application.DocIntel.Medicines;
using Chandanala.ERP.Application.DocIntel.Suppliers;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Application.Reporting.Purchases;
using Chandanala.ERP.Infrastructure.Compliance.Gst;
using Chandanala.ERP.Infrastructure.DocIntel;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Core;
using Chandanala.ERP.Infrastructure.Persistence.DocIntel;
using Chandanala.ERP.Infrastructure.Persistence.Finance;
using Chandanala.ERP.Infrastructure.Persistence.Mdm;
using Chandanala.ERP.Infrastructure.Persistence.Operations;
using Chandanala.ERP.Infrastructure.Persistence.Reporting;
using Chandanala.ERP.Infrastructure.Persistence.Repositories;
using Chandanala.ERP.Infrastructure.Persistence.Tenancy;
using Microsoft.Extensions.DependencyInjection;
namespace Chandanala.ERP.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services)
    {
        // Tenancy (fail-closed scoped tenant context + pooled connection interceptor)
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantSessionDbConnectionInterceptor>();

        // Persistence
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        // Service
        services.AddScoped<
            IMedicineService,
            Chandanala.ERP.Infrastructure.Medicines.Services.MedicineService>();
        services.AddScoped<IProductCodeGenerator, ProductCodeGenerator>();
        services.AddScoped<IMdmIngestionStateStore, PostgresMdmIngestionStateStore>();
        services.AddScoped<IRaintechOperationalPromotionStore, PostgresRaintechOperationalPromotionStore>();
        services.AddScoped<IWholesaleBatchReservationService, WholesaleBatchReservationService>();
        services.AddScoped<ISaleWorkflowService, SaleWorkflowService>();
        services.AddScoped<IStoreSettingsAtomicStore, CoreDbStoreSettingsAtomicStore>();
        services.AddScoped<IStoreSettingsService, StoreSettingsService>();
        services.AddScoped<ICreateAndLinkSupplierStore, EfCreateAndLinkSupplierStore>();
        services.AddScoped<ICreateAndLinkSupplierService, CreateAndLinkSupplierCommandHandler>();
        services.AddScoped<ICreateAndLinkMedicineSkuStore, EfCreateAndLinkMedicineSkuStore>();
        services.AddScoped<ICreateAndLinkMedicineSkuService, CreateAndLinkMedicineSkuCommandHandler>();
        services.AddScoped<IWholesaleReceivablesAgingQueryService, WholesaleReceivablesAgingQueryService>();
        services.AddScoped<IPurchaseSummaryQueryService, PurchaseSummaryQueryService>();
        services.AddScoped<IGstr1ReportService, Gstr1ReportService>();
        services.AddSingleton<IDocumentStorageService, LocalDocumentStorageService>();
        return services;
    }
}