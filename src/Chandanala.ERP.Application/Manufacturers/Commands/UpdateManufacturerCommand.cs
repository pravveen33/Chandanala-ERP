namespace Chandanala.ERP.Application.Manufacturers.Commands;

public sealed record UpdateManufacturerCommand(
    Guid Id,
    string Name,
    string? ShortName = null,
    string? LicenseNumber = null,
    string? GSTNumber = null,
    string? ContactPerson = null,
    string? Phone = null,
    string? Email = null,
    string? Address = null,
    string? City = null,
    string? State = null,
    string? Pincode = null);