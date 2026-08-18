using FluentValidation;
using UrlShortener.Auth.Constants.Errors;

namespace UrlShortener.Auth.Features.RegisterUser;

public class RegisterUserValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserValidator()
    {
        RuleFor(r => r.Email)
            .NotEmpty()
            .WithMessage("The email is required.")
            .WithErrorCode(ErrorCodes.UserRegistry.EMAIL_REQUIRED)
            .EmailAddress()
            .WithMessage(r => $"The email {r.Email} is not valid.")
            .WithErrorCode(ErrorCodes.UserRegistry.INVALID_EMAIL);

        RuleFor(r => r.Name)
            .NotEmpty()
            .MinimumLength(1)
            .WithErrorCode(ErrorCodes.UserRegistry.NAME_REQUIRED)
            .WithName(r => $"The name is required.");

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_MINIMUM_LENGTH_NOT_MET)
            .MaximumLength(50)
            .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_MAXIMUM_LENGTH_EXCEDEED)
            .Matches("[a-z]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_LOWER_CASE_REQUIRED)
                .WithMessage("La contraseña debe contener al menos una letra minúscula.")
            .Matches("[A-Z]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_UPPER_CASE_REQUIRED)
                .WithMessage("La contraseña debe contener al menos una letra mayúscula.")
            .Matches("[0-9]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_NUMBERS_REQUIRED)
                .WithMessage("La contraseña debe contener al menos un número.")
            .Matches(@"[^a-zA-Z0-9]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_SPECIAL_CHARACTERS_REQUIRED)
                .WithMessage("La contraseña debe contener al menos un carácter especial.");
    }
}