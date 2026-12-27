using System.Globalization;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Web.Localization;
using Microsoft.AspNetCore.Localization;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.AiFabric;
using Chandanala.ERP.Application.Compliance;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Infrastructure.AiFabric;
using Chandanala.ERP.Infrastructure.DocIntel;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Seed;
using Chandanala.ERP.Domain.MedicineKnowledge.Interfaces;
using Chandanala.ERP.Infrastructure.Persistence.Repositories;
using Chandanala.ERP.Web.Components;
using Chandanala.ERP.Web.Data;
using Chandanala.ERP.Web.Services;
using Chandanala.ERP.Web.Modules.Procurement.SupplierMaster.Repositories;
using Chandanala.ERP.Web.Modules.Procurement.SupplierMaster.Services;
using Chandanala.ERP.Application;
using Microsoft.EntityFrameworkCore;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
// ======================================================
// Database Configuration
// ======================================================
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "catalog")));
builder.Services.AddDbContext<CoreDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddDbContext<OperationsDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddDbContext<FinanceDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddDbContext<DocIntelDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddDbContext<AiFabricDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddDbContext<ProcurementDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddDbContext<ComplianceDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "compliance")));
builder.Services.AddScoped<ICatalogDbContext>(
    sp => sp.GetRequiredService<CatalogDbContext>());
builder.Services.AddScoped<ICoreDbContext>(
    sp => sp.GetRequiredService<CoreDbContext>());
builder.Services.AddScoped<IProcurementDbContext>(
    sp => sp.GetRequiredService<ProcurementDbContext>());
builder.Services.AddScoped<IOperationsDbContext>(
    sp => sp.GetRequiredService<OperationsDbContext>());
builder.Services.AddScoped<IFinanceDbContext>(
    sp => sp.GetRequiredService<FinanceDbContext>());
builder.Services.AddScoped<IDocIntelDbContext>(
    sp => sp.GetRequiredService<DocIntelDbContext>());
builder.Services.AddScoped<IAiFabricDbContext>(
    sp => sp.GetRequiredService<AiFabricDbContext>());
builder.Services.AddScoped<IComplianceDbContext>(
    sp => sp.GetRequiredService<ComplianceDbContext>());
builder.Services.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.AddSingleton(TimeProvider.System);
// ======================================================
// Core ERP Services
// ======================================================
builder.Services.AddScoped<SupplierService>();
builder.Services.AddScoped<PurchaseService>();
builder.Services.AddScoped<VerificationService>();
// ======================================================
// Procurement Module Services
// ======================================================
builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
builder.Services.AddScoped<ISupplierMasterService, SupplierMasterService>();
// ======================================================
// Medicine Knowledge Module Services
// ======================================================
builder.Services.AddScoped<IMedicineKnowledgeRepository, MedicineKnowledgeRepository>();
// ======================================================
// Engineering Services
// ======================================================
// Register EngineeringDashboardService here when implemented.
// Example:
// builder.Services.AddScoped<EngineeringDashboardService>();
// ======================================================
// Razor Components
// ======================================================
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var appDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var coreDbContext = scope.ServiceProvider.GetRequiredService<CoreDbContext>();
    var catalogDbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    var procurementDbContext = scope.ServiceProvider.GetRequiredService<ProcurementDbContext>();
    var operationsDbContext = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
    var financeDbContext = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
    // Apply EF Core migrations across isolated persistence boundaries
    await appDbContext.Database.MigrateAsync();
    await coreDbContext.Database.MigrateAsync();
    await catalogDbContext.Database.MigrateAsync();
    await procurementDbContext.Database.MigrateAsync();
    await operationsDbContext.Database.MigrateAsync();
    await financeDbContext.Database.MigrateAsync();
    // Seed master data
    await MasterDataSeeder.SeedAsync(catalogDbContext);
}
// ======================================================
// HTTP Pipeline
// ======================================================
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
else
{
    app.UseDeveloperExceptionPage();
}
var supportedCultures = CulturePolicy.SupportedCultures
    .Select(c => new CultureInfo(c))
    .ToArray();
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(CulturePolicy.DefaultCulture),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
};
localizationOptions.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider());
app.UseRequestLocalization(localizationOptions);
app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapGet("/culture/set", (string? culture, string? redirectUri, HttpContext httpContext) =>
{
    if (!CulturePolicy.IsSupportedCulture(culture))
    {
        return Results.BadRequest("Unsupported culture.");
    }

    if (!CulturePolicy.IsSafeLocalRedirect(redirectUri))
    {
        return Results.BadRequest("Invalid redirectUri.");
    }

    var resolvedCulture = CulturePolicy.ResolveSupportedCulture(culture);
    httpContext.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(resolvedCulture)),
        new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            IsEssential = true
        });

    return Results.LocalRedirect(redirectUri!);
});
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.Run();




