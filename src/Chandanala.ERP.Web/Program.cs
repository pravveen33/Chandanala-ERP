using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Web.Auth;
using Chandanala.ERP.Web.Localization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.RateLimiting;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.AiFabric;
using Chandanala.ERP.Application.Compliance;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Infrastructure.AiFabric;
using Chandanala.ERP.Infrastructure.DocIntel;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Seed;
using Chandanala.ERP.Infrastructure.Persistence.Tenancy;
using Chandanala.ERP.Domain.MedicineKnowledge.Interfaces;
using Chandanala.ERP.Infrastructure.Persistence.Repositories;
using Chandanala.ERP.Web.Components;
using Chandanala.ERP.Web.Data;
using Chandanala.ERP.Web.Services;
using Chandanala.ERP.Web.Services.DocIntel;
using Chandanala.ERP.Web.Services.Printing;
using Chandanala.ERP.Web.Modules.Procurement.SupplierMaster.Repositories;
using Chandanala.ERP.Web.Modules.Procurement.SupplierMaster.Services;
using Chandanala.ERP.Application;
using Microsoft.EntityFrameworkCore;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
var dataProtectionKeysPath = builder.Configuration[CloudSecurityConfig.DataProtectionKeysPathConfigKey];
if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    Directory.CreateDirectory(dataProtectionKeysPath);
    builder.Services.AddDataProtection()
        .SetApplicationName("Chandanala.ERP")
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
}
// ======================================================
// Database Configuration
// ======================================================
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()));
builder.Services.AddDbContextFactory<CatalogDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "catalog"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()),
    ServiceLifetime.Scoped);
builder.Services.AddScoped<CatalogDbContext>(
    sp => sp.GetRequiredService<IDbContextFactory<CatalogDbContext>>().CreateDbContext());
builder.Services.AddDbContextFactory<CoreDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()),
    ServiceLifetime.Scoped);
builder.Services.AddScoped<CoreDbContext>(
    sp => sp.GetRequiredService<IDbContextFactory<CoreDbContext>>().CreateDbContext());
builder.Services.AddDbContextFactory<OperationsDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()),
    ServiceLifetime.Scoped);
builder.Services.AddScoped<OperationsDbContext>(
    sp => sp.GetRequiredService<IDbContextFactory<OperationsDbContext>>().CreateDbContext());
builder.Services.AddDbContext<FinanceDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()));
builder.Services.AddDbContext<DocIntelDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()));
builder.Services.AddDbContext<AiFabricDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()));
builder.Services.AddDbContext<ProcurementDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()));
builder.Services.AddDbContext<ComplianceDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "compliance"))
        .AddInterceptors(sp.GetRequiredService<TenantSessionDbConnectionInterceptor>()));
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
builder.Services.AddScoped<Chandanala.ERP.Application.Operations.Sales.IInvoiceNumberGenerator, InvoiceNumberGenerator>();
builder.Services.AddScoped<IDocIntelDbContext>(
    sp => sp.GetRequiredService<DocIntelDbContext>());
builder.Services.AddScoped<IAiFabricDbContext>(
    sp => sp.GetRequiredService<AiFabricDbContext>());
builder.Services.AddScoped<IComplianceDbContext>(
    sp => sp.GetRequiredService<ComplianceDbContext>());
builder.Services.AddHttpClient(HttpScannerBridgeClient.HttpClientName);
builder.Services.Configure<Naps2ScannerOptions>(builder.Configuration.GetSection(Naps2ScannerOptions.SectionName));
var scannerSection = builder.Configuration.GetSection(Naps2ScannerOptions.SectionName);
var useNaps2Scanner =
    scannerSection.GetValue<bool>(nameof(Naps2ScannerOptions.Enabled)) &&
    string.Equals(
        scannerSection.GetValue<string>(nameof(Naps2ScannerOptions.Driver)) ?? Naps2ScannerOptions.DefaultDriver,
        Naps2ScannerOptions.DefaultDriver,
        StringComparison.OrdinalIgnoreCase);
if (useNaps2Scanner)
{
    builder.Services.AddScoped<Chandanala.ERP.Application.DocIntel.Services.IScannerBridgeClient, Naps2ScannerBridgeClient>();
}
else
{
    builder.Services.AddScoped<Chandanala.ERP.Application.DocIntel.Services.IScannerBridgeClient, HttpScannerBridgeClient>();
}
builder.Services.Configure<ScanInboxOptions>(builder.Configuration.GetSection(ScanInboxOptions.SectionName));
builder.Services.AddSingleton<ScanInboxProcessor>();
builder.Services.AddHostedService<ScanInboxBackgroundService>();
builder.Services.AddScoped<Chandanala.ERP.Application.Core.Printing.ISystemPrinterDiscoveryService, WindowsSystemPrinterDiscoveryService>();
builder.Services.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.AddRaintechAutoFillProvider(builder.Configuration);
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
const long MaxRequestBodyBytes = 15L * 1024 * 1024;
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = MaxRequestBodyBytes;
});
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = MaxRequestBodyBytes;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth-login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("culture-set", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(AuthPolicy.ConfigureCookieOptions);
builder.Services.AddAuthorization(AuthPolicy.ConfigureAuthorizationOptions);
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Chandanala.ERP.Application.Core.Settings.IStoreSettingsActorAccessor, WebStoreSettingsActorAccessor>();
builder.Services.AddScoped<Chandanala.ERP.Application.DocIntel.Suppliers.ISupplierLinkActorAccessor, WebSupplierLinkActorAccessor>();
builder.Services.AddScoped<CircuitHandler, TenantContextCircuitHandler>();
builder.Services.AddLocalization();
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.HttpOnly = true;
});
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
var app = builder.Build();
var runMigrationsOnStartup = builder.Configuration.GetValue("Database:RunMigrationsOnStartup", defaultValue: true);
using (var scope = app.Services.CreateScope())
{
    var coreDbContext = scope.ServiceProvider.GetRequiredService<CoreDbContext>();
    var catalogDbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    var operationsDbContext = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
    var financeDbContext = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();

    if (runMigrationsOnStartup)
    {
        var appDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var procurementDbContext = scope.ServiceProvider.GetRequiredService<ProcurementDbContext>();
        var complianceDbContext = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        // Apply EF Core migrations across isolated persistence boundaries
        await appDbContext.Database.MigrateAsync();
        await coreDbContext.Database.MigrateAsync();
        await catalogDbContext.Database.MigrateAsync();
        await procurementDbContext.Database.MigrateAsync();
        await operationsDbContext.Database.MigrateAsync();
        await financeDbContext.Database.MigrateAsync();
        await complianceDbContext.Database.MigrateAsync();
    }
    else
    {
        app.Logger.LogInformation("Skipping startup database migrations (Database:RunMigrationsOnStartup=false).");
    }

    // Seed master data
    await MasterDataSeeder.SeedAsync(catalogDbContext);
    await MedicineCategorySeeder.SeedAsync(catalogDbContext);
    await MedicineClassificationSeeder.SeedAsync(catalogDbContext);
    await FinanceChartOfAccountsSeeder.SeedAsync(financeDbContext);
    await InventoryLocationSeeder.SeedAsync(operationsDbContext);
    await RbacRoleSeeder.SeedAsync(coreDbContext);
}
// ======================================================
// HTTP Pipeline
// ======================================================
app.UseForwardedHeaders(CloudSecurityConfig.BuildForwardedHeadersOptions(app.Configuration));
app.Use(async (context, next) =>
{
    CloudSecurityConfig.ApplySecurityHeaders(context.Response.Headers);
    await next();
});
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
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<TenantContextMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();
app.MapPost("/auth/login", async (
    HttpContext httpContext,
    ICoreDbContext coreDb,
    IAntiforgery antiforgery,
    ILogger<Program> logger) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(httpContext);
    }
    catch (AntiforgeryValidationException ex)
    {
        logger.LogWarning(
            "Antiforgery validation failed on /auth/login: {Reason} (TraceId: {TraceId}).",
            ex.Message,
            httpContext.TraceIdentifier);
        return Results.BadRequest("Invalid antiforgery token.");
    }

    string? returnUrl = null;
    try
    {
        var form = await httpContext.Request.ReadFormAsync(httpContext.RequestAborted);
        var username = form["username"].ToString().Trim();
        var password = form["password"].ToString();
        returnUrl = form["returnUrl"].ToString();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return Results.LocalRedirect("/login?error=1");
        }

        var user = await coreDb.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username, httpContext.RequestAborted);

        if (user is null || !user.IsActive)
        {
            return Results.LocalRedirect("/login?error=1");
        }

        var hasher = new PasswordHasher<string>();
        var verifyResult = hasher.VerifyHashedPassword(username, user.PasswordHash, password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            return Results.LocalRedirect("/login?error=1");
        }

        var roleNames = await (
            from ur in coreDb.UserRoles.AsNoTracking()
            join r in coreDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.UserId == user.Id && ur.IsActive && r.IsActive
            select r.Name)
            .ToListAsync(httpContext.RequestAborted);

        Guid? tenantId = null;
        if (coreDb is CoreDbContext loginCoreDb && loginCoreDb.Database.IsNpgsql())
        {
            var loginConn = loginCoreDb.Database.GetDbConnection();
            var openedLoginConn = loginConn.State != System.Data.ConnectionState.Open;
            if (openedLoginConn)
            {
                await loginCoreDb.Database.OpenConnectionAsync(httpContext.RequestAborted);
            }

            try
            {
                await using var cmd = loginConn.CreateCommand();
                cmd.CommandText = "SELECT core.resolve_login_tenant_id(@p_user_id);";
                var param = cmd.CreateParameter();
                param.ParameterName = "@p_user_id";
                param.Value = user.Id;
                cmd.Parameters.Add(param);

                var scalar = await cmd.ExecuteScalarAsync(httpContext.RequestAborted);
                if (scalar is Guid resolvedGuid && resolvedGuid != Guid.Empty)
                {
                    tenantId = resolvedGuid;
                }
            }
            finally
            {
                if (openedLoginConn)
                {
                    await loginCoreDb.Database.CloseConnectionAsync();
                }
            }
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username)
        };

        if (tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            claims.Add(new Claim(AuthPolicy.TenantIdClaimType, tenantId.Value.ToString("D")));
        }

        foreach (var roleName in roleNames.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            claims.Add(new Claim(ClaimTypes.Role, roleName));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(AuthPolicy.SessionDuration)
            });

        var safeReturnUrl = AuthPolicy.ResolveSafeReturnUrl(returnUrl);
        return Results.LocalRedirect(safeReturnUrl);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Unexpected error during login request (TraceId: {TraceId}).", httpContext.TraceIdentifier);
        return Results.LocalRedirect("/login?error=1");
    }
}).AllowAnonymous().RequireRateLimiting("auth-login");

app.MapPost("/auth/signup", async (
    HttpContext httpContext,
    ICoreDbContext coreDb,
    IAntiforgery antiforgery,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(httpContext);
    }
    catch (AntiforgeryValidationException ex)
    {
        logger.LogWarning(
            "Antiforgery validation failed on /auth/signup: {Reason} (TraceId: {TraceId}).",
            ex.Message,
            httpContext.TraceIdentifier);
        return Results.BadRequest("Invalid antiforgery token.");
    }

    try
    {
        await using var signupTx = coreDb is CoreDbContext concreteCoreDb && concreteCoreDb.Database.IsNpgsql()
            ? await concreteCoreDb.Database.BeginTransactionAsync(httpContext.RequestAborted)
            : null;
        if (signupTx is not null && coreDb is CoreDbContext lockDb)
        {
            await lockDb.Database.ExecuteSqlRawAsync(
                "SELECT pg_advisory_xact_lock(7349182051);",
                httpContext.RequestAborted);
        }

        var allowPublicSignup = configuration.GetValue<bool>(AuthPolicy.AllowPublicSignupConfigKey);
        var hasActiveOwner = await (
            from ur in coreDb.UserRoles.AsNoTracking()
            join u in coreDb.Users.AsNoTracking() on ur.UserId equals u.Id
            join r in coreDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.IsActive && u.IsActive && r.IsActive && r.Name == "Owner"
            select u.Id)
            .AnyAsync(httpContext.RequestAborted);

        if (!AuthPolicy.IsSignupAllowed(hasActiveOwner, allowPublicSignup))
        {
            logger.LogWarning(
                "Blocked self-service signup attempt because an active Owner already exists and {ConfigKey} is false (TraceId: {TraceId}).",
                AuthPolicy.AllowPublicSignupConfigKey,
                httpContext.TraceIdentifier);
            return Results.LocalRedirect("/signup?signupError=closed");
        }

        var form = await httpContext.Request.ReadFormAsync(httpContext.RequestAborted);
        var username = form["username"].ToString().Trim();
        var password = form["password"].ToString();
        var confirmPassword = form["confirmPassword"].ToString();
        var businessName = form["businessName"].ToString().Trim();
        var businessTypeRaw = form["businessType"].ToString().Trim();
        var ownerFullName = form["ownerFullName"].ToString().Trim();
        var mobileNumber = form["mobileNumber"].ToString().Trim();
        var email = form["email"].ToString().Trim();
        var dl20B = AuthPolicy.NormalizeOptional(form["drugLicenceNo20B"].ToString());
        var dl21B = AuthPolicy.NormalizeOptional(form["drugLicenceNo21B"].ToString());
        var dlValidTillRaw = form["drugLicenceValidTill"].ToString().Trim();
        var gstin = AuthPolicy.NormalizeOptionalUpper(form["gstin"].ToString());
        var panNumber = AuthPolicy.NormalizeOptionalUpper(form["panNumber"].ToString());
        var fssaiNumber = AuthPolicy.NormalizeOptional(form["fssaiNumber"].ToString());
        var pharmacistName = AuthPolicy.NormalizeOptional(form["registeredPharmacistName"].ToString());
        var pharmacistRegNo = AuthPolicy.NormalizeOptional(form["pharmacistRegistrationNo"].ToString());
        var addressHouseNo = form["addressHouseNo"].ToString().Trim();
        var addressStreet = form["addressStreet"].ToString().Trim();
        var legacyAddressLine1 = form["addressLine1"].ToString().Trim();
        var addressLine1 = !string.IsNullOrWhiteSpace(addressHouseNo) || !string.IsNullOrWhiteSpace(addressStreet)
            ? string.Join(", ", new[] { addressHouseNo, addressStreet }.Where(p => !string.IsNullOrWhiteSpace(p)))
            : legacyAddressLine1;
        var city = form["city"].ToString().Trim();
        var state = form["state"].ToString().Trim();
        var pincode = form["pincode"].ToString().Trim();

        if (string.IsNullOrWhiteSpace(username) ||
            password.Length < 8 ||
            !string.Equals(password, confirmPassword, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(businessName) ||
            string.IsNullOrWhiteSpace(ownerFullName) ||
            string.IsNullOrWhiteSpace(mobileNumber) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(addressLine1) ||
            string.IsNullOrWhiteSpace(city) ||
            string.IsNullOrWhiteSpace(state) ||
            string.IsNullOrWhiteSpace(pincode))
        {
            return Results.LocalRedirect("/signup?signupError=validation");
        }

        if (!AuthPolicy.IsValidAddressLine1(addressLine1))
        {
            return Results.LocalRedirect("/signup?signupError=validation");
        }

        if (!AuthPolicy.TryNormalizeIndianState(state, out var canonicalState) || canonicalState is null)
        {
            return Results.LocalRedirect("/signup?signupError=validation");
        }
        state = canonicalState;

        if (!Enum.TryParse<Chandanala.ERP.Domain.Core.PharmacyBusinessType>(businessTypeRaw, ignoreCase: true, out var businessType))
        {
            return Results.LocalRedirect("/signup?signupError=validation");
        }

        if (!AuthPolicy.TryParseOptionalDate(dlValidTillRaw, out var dlValidTill))
        {
            return Results.LocalRedirect("/signup?signupError=validation");
        }

        var (taxValid, taxErrorCode) = AuthPolicy.ValidateOptionalTaxFields(gstin, panNumber, fssaiNumber);
        if (!taxValid)
        {
            return Results.LocalRedirect($"/signup?signupError={taxErrorCode}");
        }

        var usernameExists = await coreDb.Users
            .AsNoTracking()
            .AnyAsync(u => u.Username.ToLower() == username.ToLower(), httpContext.RequestAborted);
        if (usernameExists)
        {
            return Results.LocalRedirect("/signup?signupError=username");
        }

        if (!string.IsNullOrEmpty(gstin))
        {
            bool gstinExists = false;
            if (coreDb is CoreDbContext gstinCoreDb && gstinCoreDb.Database.IsNpgsql())
            {
                var gstinConn = gstinCoreDb.Database.GetDbConnection();
                var openedGstinConn = gstinConn.State != System.Data.ConnectionState.Open;
                if (openedGstinConn)
                {
                    await gstinCoreDb.Database.OpenConnectionAsync(httpContext.RequestAborted);
                }

                try
                {
                    await using var cmd = gstinConn.CreateCommand();
                    cmd.CommandText = "SELECT core.organization_gstin_exists(@p_gstin);";
                    var param = cmd.CreateParameter();
                    param.ParameterName = "@p_gstin";
                    param.Value = gstin;
                    cmd.Parameters.Add(param);

                    var scalar = await cmd.ExecuteScalarAsync(httpContext.RequestAborted);
                    gstinExists = scalar is bool exists && exists;
                }
                finally
                {
                    if (openedGstinConn)
                    {
                        await gstinCoreDb.Database.CloseConnectionAsync();
                    }
                }
            }

            if (gstinExists)
            {
                return Results.LocalRedirect("/signup?signupError=gstin_exists");
            }
        }

        var hasher = new PasswordHasher<string>();
        var passwordHash = hasher.HashPassword(username, password);
        var user = Chandanala.ERP.Domain.Administration.Entities.User.Create(username, passwordHash, isActive: true);
        coreDb.Users.Add(user);

        var ownerRole = await coreDb.Roles
            .FirstOrDefaultAsync(r => r.Name == "Owner", httpContext.RequestAborted);
        if (ownerRole is null)
        {
            ownerRole = Chandanala.ERP.Domain.Administration.Entities.Role.Create(
                "Owner",
                "Self-registered pharmacy / distribution business owner",
                isActive: true);
            coreDb.Roles.Add(ownerRole);
        }

        var userRole = Chandanala.ERP.Domain.Administration.Entities.UserRole.Create(user.Id, ownerRole.Id, isActive: true);
        coreDb.UserRoles.Add(userRole);

        var profile = Chandanala.ERP.Domain.Core.OrganizationProfile.Create(
            ownerUserId: user.Id,
            businessName: businessName,
            businessType: businessType,
            ownerFullName: ownerFullName,
            mobileNumber: mobileNumber,
            email: email,
            addressLine1: addressLine1,
            city: city,
            state: state,
            pincode: pincode,
            createdAtUtc: DateTimeOffset.UtcNow,
            drugLicenceNo20B: dl20B,
            drugLicenceNo21B: dl21B,
            drugLicenceValidTill: dlValidTill,
            gstin: gstin,
            panNumber: panNumber,
            fssaiNumber: fssaiNumber,
            registeredPharmacistName: pharmacistName,
            pharmacistRegistrationNo: pharmacistRegNo);
        coreDb.OrganizationProfiles.Add(profile);
        if (signupTx is not null && coreDb is CoreDbContext tenantBindDb)
        {
            await tenantBindDb.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.tenant_id', {0}, true);",
                [profile.Id.ToString("D")],
                httpContext.RequestAborted);
        }

        await coreDb.SaveChangesAsync(httpContext.RequestAborted);
        if (signupTx is not null)
        {
            await signupTx.CommitAsync(httpContext.RequestAborted);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, "Owner"),
            new(AuthPolicy.TenantIdClaimType, profile.Id.ToString("D"))
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(AuthPolicy.SessionDuration)
            });

        return Results.LocalRedirect("/");
    }
    catch (ArgumentException ex)
    {
        logger.LogWarning(ex, "Signup validation error (ParamName: {ParamName}, TraceId: {TraceId}).", ex.ParamName, httpContext.TraceIdentifier);
        return Results.LocalRedirect("/signup?signupError=validation");
    }
    catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && AuthPolicy.IsUniqueViolationSqlState(pg.SqlState))
    {
        logger.LogWarning(
            ex,
            "Signup conflict due to unique constraint violation {ConstraintName} (TraceId: {TraceId}).",
            pg.ConstraintName,
            httpContext.TraceIdentifier);
        return Results.LocalRedirect("/signup?signupError=duplicate");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Unexpected error during signup request (TraceId: {TraceId}).", httpContext.TraceIdentifier);
        return Results.LocalRedirect("/signup?signupError=failed");
    }
}).AllowAnonymous().RequireRateLimiting("auth-login");
app.MapPost("/auth/logout", async (HttpContext httpContext, IAntiforgery antiforgery, ILogger<Program> logger) =>
{
    try
    {
        await antiforgery.ValidateRequestAsync(httpContext);
    }
    catch (AntiforgeryValidationException ex)
    {
        logger.LogWarning(
            "Antiforgery validation failed on /auth/logout: {Reason} (TraceId: {TraceId}).",
            ex.Message,
            httpContext.TraceIdentifier);
        return Results.BadRequest("Invalid antiforgery token.");
    }

    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/login");
}).AllowAnonymous();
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
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            IsEssential = true
        });

    return Results.LocalRedirect(redirectUri!);
}).AllowAnonymous().RequireRateLimiting("culture-set");
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" })).AllowAnonymous();

app.MapStaticAssets().AllowAnonymous();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.Run();




