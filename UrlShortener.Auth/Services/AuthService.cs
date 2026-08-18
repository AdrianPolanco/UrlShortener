using System.Diagnostics;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using UrlShortener.Auth.Constants.Errors;
using UrlShortener.Auth.Contracts;
using UrlShortener.Auth.Features.RegisterUser;
using UrlShortener.Auth.Helpers;
using UrlShortener.Auth.Services.Interfaces;

namespace UrlShortener.Auth.Services;

public class AuthService(
    ActivitySource activitySource,
    ApplicationDbContext dbContext,
    IValidator<RegisterUserRequest> userRegisterValidator,
    ILogger<AuthService> logger): IAuthService
{
    public async Task<Result<string>> RegisterAsync(RegisterUserRequest request, CancellationToken cancellationToken)
    {
        using var activity = activitySource.StartActivity("Register user");
        logger.LogInformation("Validating registration request. {@Body}", request);
        var validation = userRegisterValidator.Validate(request);

        var errors = new HashSet<Error>();

        if (validation.Errors.Any())
        {
            validation.Errors.ForEach(result =>
            {
               errors.Add(
                new(result.ErrorCode, 
                result.ErrorMessage, 
                result.AttemptedValue.ToString()));
            });

            logger.LogInformation("Found errors during registration request: {@Errors}", errors);
            var reasons = ObservabilityHelper.ExtractReasons(errors);
            activity?.AddEvent(new("user.register.validation_failed", tags: [.. reasons]));
            activity?.SetStatus(ActivityStatusCode.Error, "The request body has validation errors.");
            return Result<string>.Failure(errors);
        }

        activity?.AddEvent(new("user.register.validation_passed"));

        var userEmail = await dbContext.Users
            .Where(u => u.Email == request.Email)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(userEmail))
        {
           var emailFoundError = new Error(
                ErrorCodes.UserRegistry.USER_ALREADY_EXISTING, 
                $"Email already exists.", 
                request.Email);

            var reasons = ObservabilityHelper.ExtractReasons([emailFoundError]);
            logger.LogInformation("Email already existing: {Email}", userEmail);

            activity?.AddEvent(new("user.register.existing_email", tags: [.. reasons]));
            activity?.SetStatus(ActivityStatusCode.Error, "The email provided already exists.");
            return Result<string>.Failure(emailFoundError);
        }

        var passwordHash = PasswordHasher.Hash(request.Password);

        activity?.AddEvent(new("user.register.password_hashed"));

        var user = new User
        {
            Name = request.Name,
            Email = request.Email,
            PasswordHash = passwordHash
        };

        await dbContext.Users.AddAsync(user, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User registered in database: {UserId}", user.Id);
        activity?.AddEvent(new("user.register.success"));
        activity?.SetStatus(ActivityStatusCode.Ok);

        return Result<string>.Success(user.Email);
    }
}