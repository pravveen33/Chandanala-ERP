namespace Chandanala.ERP.Application.Compliance.Dispensing;

public interface IDispensingValidationService
{
    DispensingValidationResult Validate(DispensingValidationRequest request);
}
