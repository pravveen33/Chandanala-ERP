namespace Chandanala.ERP.Application.Manufacturers.DTOs;

public sealed class ManufacturerDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? ShortName { get; init; }
    public string? LicenseNumber { get; init; }
    public string? GSTNumber { get; init; }
    public string? ContactPerson { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? Address { get; init; }
    public string? City { get; init; }
    public string? State { get; init; }
    public string? Pincode { get; init; }
    public bool IsActive { get; init; }
}