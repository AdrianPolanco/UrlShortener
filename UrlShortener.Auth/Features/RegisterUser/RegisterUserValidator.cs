using FluentValidation;

namespace UrlShortener.Auth.Features.RegisterUser;

public class RegisterUserValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserValidator()
    {
        RuleFor(r => r.Email)
            .NotEmpty()
            .WithMessage("The email is required.")
            .WithErrorCode(UserRegistrerErrors.EMAIL_REQUIRED)
            .EmailAddress()
            // No email interpolation: this message ends up as an Error.Description,
            // which ObservabilityHelper.ExtractReasons puts on the span as a tag value —
            // spans aren't covered by Serilog's masking, so PII here would leak to Tempo.
            .WithMessage("The email provided is not a valid email address.")
            .WithErrorCode(UserRegistrerErrors.INVALID_EMAIL);

        RuleFor(r => r.Name)
            .NotEmpty()
            .WithErrorCode(UserRegistrerErrors.NAME_REQUIRED)
            .WithMessage("The name is required.");

        RuleFor(x => x.Password)
            .NotEmpty()
            .WithErrorCode(UserRegistrerErrors.PASSWORD_REQUIRED)
            .WithMessage("The password is required.")
            .MinimumLength(8)
            .WithErrorCode(UserRegistrerErrors.PASSWORD_MINIMUM_LENGTH_NOT_MET)
            .WithMessage("The password must have at least 8 characters.")
            .MaximumLength(50)
            .WithErrorCode(UserRegistrerErrors.PASSWORD_MAXIMUM_LENGTH_EXCEDEED)
            .WithMessage("The password provided exceeds the maximum of 50 characters.")
            .Matches("[a-z]")
                .WithErrorCode(UserRegistrerErrors.PASSWORD_LOWER_CASE_REQUIRED)
                .WithMessage("The password must have lowercase characters.")
            .Matches("[A-Z]")
                .WithErrorCode(UserRegistrerErrors.PASSWORD_UPPER_CASE_REQUIRED)
                .WithMessage("The password must have uppercase characters.")
            .Matches("[0-9]")
                .WithErrorCode(UserRegistrerErrors.PASSWORD_NUMBERS_REQUIRED)
                .WithMessage("The password must have at least one number.")
            .Matches(@"[^a-zA-Z0-9]")
                .WithErrorCode(UserRegistrerErrors.PASSWORD_SPECIAL_CHARACTERS_REQUIRED)
                .WithMessage("The password must have at least one special character.");
    }
}