using Chandanala.ERP.Application.Common.Interfaces;
using Chandanala.ERP.Application.Common.Interfaces.Persistence;
using Chandanala.ERP.Application.Medicines.CommandHandlers;
using Chandanala.ERP.Application.Medicines.QueryHandlers;
using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;
namespace Chandanala.ERP.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services)
    {
        // Persistence
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        // Query handlers
        services.AddScoped<GetMedicinesQueryHandler>();
        services.AddScoped<GetMedicineByIdQueryHandler>();
        services.AddScoped<SearchMedicineQueryHandler>();
        // Command handlers
        services.AddScoped<CreateMedicineCommandHandler>();
        services.AddScoped<UpdateMedicineCommandHandler>();
        services.AddScoped<DeleteMedicineCommandHandler>();
        // Service
        services.AddScoped<
            IMedicineService,
            Chandanala.ERP.Infrastructure.Medicines.Services.MedicineService>();
        return services;
    }
}