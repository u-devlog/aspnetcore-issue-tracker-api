using FluentValidation;
using Starter.Api.DTOs.Auth;

namespace Starter.Api.Validators;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.Password).NotEmpty().Length(10, 128);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
    }
}
