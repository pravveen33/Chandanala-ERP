namespace Chandanala.ERP.Application.Medicines.Services;

public interface IProductCodeGenerator
{
    Task<string> NextProductCodeAsync(
        string prefix = "MED",
        CancellationToken cancellationToken = default);
}
