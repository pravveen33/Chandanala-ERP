using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class CoreDbContextFactory : IDesignTimeDbContextFactory<CoreDbContext>
{
    public CoreDbContext CreateDbContext(string[] args)
    {
        var connectionString = DesignTimeConnectionResolver.ResolveDefaultConnection();
        var optionsBuilder = new DbContextOptionsBuilder<CoreDbContext>();
        optionsBuilder.UseNpgsql(connectionString);
        return new CoreDbContext(optionsBuilder.Options);
    }
}
public sealed class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var connectionString = DesignTimeConnectionResolver.ResolveDefaultConnection();
        var optionsBuilder = new DbContextOptionsBuilder<CatalogDbContext>();
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsqlOptions => npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "catalog"));
        return new CatalogDbContext(optionsBuilder.Options);
    }
}
public sealed class ComplianceDbContextFactory : IDesignTimeDbContextFactory<ComplianceDbContext>
{
    public ComplianceDbContext CreateDbContext(string[] args)
    {
        var connectionString = DesignTimeConnectionResolver.ResolveDefaultConnection();
        var optionsBuilder = new DbContextOptionsBuilder<ComplianceDbContext>();
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsqlOptions => npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "compliance"));
        return new ComplianceDbContext(optionsBuilder.Options);
    }
}
public sealed class FinanceDbContextFactory : IDesignTimeDbContextFactory<FinanceDbContext>
{
    public FinanceDbContext CreateDbContext(string[] args)
    {
        var connectionString = DesignTimeConnectionResolver.ResolveDefaultConnection();
        var optionsBuilder = new DbContextOptionsBuilder<FinanceDbContext>();
        optionsBuilder.UseNpgsql(connectionString);
        return new FinanceDbContext(optionsBuilder.Options);
    }
}
internal static class DesignTimeConnectionResolver
{
    public static string ResolveDefaultConnection()
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        var envConnection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (!string.IsNullOrWhiteSpace(envConnection))
        {
            return envConnection;
        }
        var currentDir = Directory.GetCurrentDirectory();
        var webProjectDir = File.Exists(Path.Combine(currentDir, "appsettings.json"))
            ? currentDir
            : Path.Combine(currentDir, "src", "Chandanala.ERP.Web");
        var environmentName =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ??
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ??
            "Development";
        var connectionString =
            TryReadConnectionString(Path.Combine(webProjectDir, $"appsettings.{environmentName}.json")) ??
            TryReadConnectionString(Path.Combine(webProjectDir, "appsettings.json"));
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            // Non-secret placeholder for offline EF design-time model/snapshot checks (e.g., verify-invariants.ps1 / CI).
            return "Host=localhost;Port=5432;Database=chandanala_designtime;Username=postgres";
        }
        return connectionString;
    }
    private static string? TryReadConnectionString(string jsonPath)
    {
        if (!File.Exists(jsonPath))
        {
            return null;
        }
        using var stream = File.OpenRead(jsonPath);
        using var document = JsonDocument.Parse(stream);
        if (document.RootElement.TryGetProperty("ConnectionStrings", out var connStrings) &&
            connStrings.TryGetProperty("DefaultConnection", out var defaultConn) &&
            defaultConn.ValueKind == JsonValueKind.String)
        {
            return defaultConn.GetString();
        }
        return null;
    }
}
