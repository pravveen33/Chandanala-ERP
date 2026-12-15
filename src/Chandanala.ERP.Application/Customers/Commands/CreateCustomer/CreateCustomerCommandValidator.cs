using FluentValidation;
namespace Chandanala.ERP.Application.Customers.Commands.CreateCustomer;

public sealed class CreateCustomerCommandValidator
    : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerCode)
            .NotEmpty()
            .MaximumLength(30)
            .Matches(@"^[A-Za-z0-9\-_]+$")
            .WithMessage("Customer code may contain only letters, digits, hyphens and underscores.");
        RuleFor(x => x.FullName)
            .NotEmpty()
            .MaximumLength(200);
        RuleFor(x => x.PhoneNumber)
            .NotEmpty()
            .Matches(@"^[6-9]\d{9}$")
            .WithMessage("Phone number must be a 10-digit Indian mobile starting with 6-9.");
        RuleFor(x => x.Email)
            .EmailAddress()
            .MaximumLength(256)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.AddressLine1)
            .NotEmpty()
            .MaximumLength(200);
        RuleFor(x => x.City)
            .NotEmpty()
            .MaximumLength(100);
        RuleFor(x => x.State)
            .NotEmpty()
            .MaximumLength(100);
        RuleFor(x => x.PostalCode)
            .NotEmpty()
            .MaximumLength(20)
            .Matches(@"^[0-9]{6}$")
            .WithMessage("Postal code must be a 6-digit Indian PIN.");
    }
}