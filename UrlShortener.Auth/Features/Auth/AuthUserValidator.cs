using FluentValidation;

namespace UrlShortener.Auth.Features.Auth;

public class AuthUserValidator : AbstractValidator<AuthUserRequest>
{
    public AuthUserValidator()
    {
        RuleFor(r => r.Email)
            .NotEmpty()
            .WithErrorCode(AuthUserErrors.EMAIL_REQUIRED)
            .WithMessage("The email field is required.")
            .EmailAddress()
            .WithErrorCode(AuthUserErrors.INVALID_EMAIL)
            .WithMessage("The email provided is not a valid email address.");

        RuleFor(r => r.Password)
            .NotEmpty()
            .WithErrorCode(AuthUserErrors.PASSWORD_REQUIRED)
            .WithMessage("The password field is required.");
    }
}
