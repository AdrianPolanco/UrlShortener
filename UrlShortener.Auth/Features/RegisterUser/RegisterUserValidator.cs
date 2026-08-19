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
            .WithErrorCode(ErrorCodes.UserRegistry.NAME_REQUIRED)
            .WithMessage("The name is required.");

        RuleFor(x => x.Password)
            .NotEmpty()
            .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_REQUIRED)
            .WithMessage("The password is required.")
            .MinimumLength(8)
            .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_MINIMUM_LENGTH_NOT_MET)
            .WithMessage("The password must have at least 8 characters.")
            .MaximumLength(50)
            .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_MAXIMUM_LENGTH_EXCEDEED)
            .WithMessage("The password provided exceeds the maximum of 50 characters.")
            .Matches("[a-z]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_LOWER_CASE_REQUIRED)
                .WithMessage("The password must have lowercase characters.")
            .Matches("[A-Z]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_UPPER_CASE_REQUIRED)
                .WithMessage("The password must have uppercase characters.")
            .Matches("[0-9]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_NUMBERS_REQUIRED)
                .WithMessage("The password must have at least one number.")
            .Matches(@"[^a-zA-Z0-9]")
                .WithErrorCode(ErrorCodes.UserRegistry.PASSWORD_SPECIAL_CHARACTERS_REQUIRED)
                .WithMessage("The password must have at least one special character.");
    }
}