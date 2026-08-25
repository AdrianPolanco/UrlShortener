using System.Diagnostics;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Features.RegisterUser;
using UrlShortener.Auth.Helpers;
using UrlShortener.Auth.Services.Interfaces;
using UrlShortener.ServiceDefaults.Contracts;
using UrlShortener.ServiceDefaults.Helpers;
using UrlShortener.ServiceDefaults.Observability;

namespace UrlShortener.Auth.Services;

public sealed class AuthService(
    ActivitySource activitySource,
    ApplicationDbContext dbContext,
    IValidator<RegisterUserRequest> registerValidator,
    IValidator<AuthUserRequest> authValidator,
    RegisterUserMetrics registerMetrics,
    AuthUserMetrics authMetrics,
    PasswordHasherMetrics passwordMetrics,
    IJwtGenerator jwtGenerator,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<Result<string>> RegisterAsync(RegisterUserRequest request, CancellationToken cancellationToken)
    {
        using var op = OperationTelemetry.Start(
            activitySource, TelemetryNames.Spans.RegisterUser, registerMetrics, AuthErrorTypes.Registration);

        // No {@Body}: even with the RegisterUserRequest destructuring policy redacting
        // Email/Password, the trace id already correlates this line to the request, so
        // there is nothing this buys beyond one more place PII could leak from later.
        logger.LogInformation("Validating registration request.");

        var validation = registerValidator.Validate(request);

        if (!validation.IsValid)
        {
            var errors = validation.Errors.NormalizeErrors([]);
            logger.LogInformation("Registration request failed validation: {@Errors}", errors);

            return op.Fail<string>(
                TelemetryNames.Events.UserRegisterValidationFailed,
                "The request body has validation errors.",
                errors);
        }

        op.AddEvent(TelemetryNames.Events.UserRegisterValidationPassed);

        var existingEmail = await dbContext.Users
            .Where(u => u.Email == request.Email)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(existingEmail))
        {
            logger.LogInformation("Registration attempted with an email already on file.");

            // The one place echoing the attempted value back is intentional and safe:
            // the client just sent this email itself, so there is nothing to leak.
            return op.Fail<string>(
                TelemetryNames.Events.ExistingEmail,
                "The email provided already exists.",
                new Error(UserRegistrerErrors.USER_ALREADY_EXISTING, "Email already exists.", request.Email));
        }

        var passwordHash = HashPassword(request.Password);
        op.AddEvent(TelemetryNames.Events.PasswordHashed);

        var user = new User
        {
            Name = request.Name,
            Email = request.Email,
            PasswordHash = passwordHash
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User registered in database: {UserId}", user.Id);

        op.SetTag(TelemetryNames.Attributes.UserId, user.Id);
        return op.Succeed(user.Email, TelemetryNames.Events.Success);
    }

    private string HashPassword(string password)
    {
        using var op = OperationTelemetry.Start(
            activitySource, TelemetryNames.Spans.PasswordHash, passwordMetrics, AuthErrorTypes.Registration);

        op.SetTag(TelemetryNames.Attributes.HashAlgorithm, TelemetryNames.Values.HashAlgorithm)
          .SetTag(TelemetryNames.Attributes.HashIterations, PasswordHasher.Iterations);

        var hash = PasswordHasher.Hash(password);

        op.Complete();
        return hash;
    }

    public async Task<Result<AuthUserDto>> AuthenticateAsync(AuthUserRequest request, CancellationToken cancellationToken)
    {
        using var op = OperationTelemetry.Start(
            activitySource, TelemetryNames.Spans.AuthUser, authMetrics.Authentication, AuthErrorTypes.Authentication);

        // No {@Body}: AuthUserRequest carries a plaintext password and — unlike
        // RegisterUserRequest — had no Serilog destructuring policy of its own, so
        // destructuring it here would have written the password straight to Loki.
        logger.LogInformation("Validating authentication request.");

        var validation = authValidator.Validate(request);

        if (!validation.IsValid)
        {
            var errors = validation.Errors.NormalizeErrors([]);
            logger.LogInformation("Authentication request failed validation: {@Errors}", errors);

            return op.Fail<AuthUserDto>(
                TelemetryNames.Events.UserAuthValidationFailed,
                "The request body has validation errors.",
                errors);
        }

        op.AddEvent(TelemetryNames.Events.UserAuthValidationPassed);

        var credentials = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Email == request.Email)
            .Select(u => new { u.Id, u.PasswordHash })
            .FirstOrDefaultAsync(cancellationToken);

        if (credentials is null)
        {
            // Same error code and the same code shape as a wrong password, so the
            // response never tells a caller which emails exist. The distinct *span
            // event* keeps the two distinguishable to us, in a trace the client never
            // sees.
            logger.LogWarning("Failed login attempt: no account for the supplied email.");

            return op.Fail<AuthUserDto>(
                TelemetryNames.Events.UserNotFound,
                "The user was not found.",
                new Error(AuthUserErrors.INVALID_CREDENTIALS, "The credentials introduced are not valid."));
        }

        if (!VerifyPassword(request.Password, credentials.PasswordHash))
        {
            logger.LogWarning("Failed login attempt for user {UserId}: incorrect password.", credentials.Id);

            return op.Fail<AuthUserDto>(
                TelemetryNames.Events.PasswordVerificationFailed,
                "Incorrect password.",
                new Error(AuthUserErrors.INVALID_CREDENTIALS, "The credentials introduced are not valid."));
        }

        op.AddEvent(TelemetryNames.Events.PasswordVerified);

        var tokenResult = jwtGenerator.Generate(credentials.Id);

        if (!tokenResult.IsSuccess)
        {
            // Previously this returned with no telemetry whatsoever: no event, no
            // status, no duration — a signing failure was invisible in both traces and
            // metrics.
            return op.FailFrom<AuthUserDto, AccessToken>(
                TelemetryNames.Events.TokenEmissionFailed,
                "The access token could not be issued.",
                tokenResult);
        }

        var refreshResult = jwtGenerator.CreateRefreshToken(credentials.Id);

        // Previously .Data was dereferenced without ever checking IsSuccess.
        if (!refreshResult.IsSuccess)
        {
            return op.FailFrom<AuthUserDto, RefreshTokenIssue>(
                TelemetryNames.Events.RefreshTokenEmissionFailed,
                "The refresh token could not be issued.",
                refreshResult);
        }

        // The single commit for this operation. JwtGenerator only stages the refresh
        // token; nothing is written until here, so a signing failure above leaves no
        // orphan row.
        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = tokenResult.Data!;
        var refreshToken = refreshResult.Data!;

        var dto = new AuthUserDto(
            accessToken.Token,
            new RefreshTokenDto(
                refreshToken.Token,
                (int)(refreshToken.ExpiresAt - refreshToken.CreatedAt).TotalSeconds,
                refreshToken.CreatedAt),
            TokenTypes.Bearer,
            accessToken.ExpiresInSeconds);

        op.SetTag(TelemetryNames.Attributes.UserId, credentials.Id)
          .SetTag(TelemetryNames.Attributes.TokenId, accessToken.TokenId);

        // Success now records a duration, an event and an Ok status — none of which the
        // previous success path did, which meant the histogram only ever saw failures.
        return op.Succeed(dto, TelemetryNames.Events.UserAuthSuccess);
    }

    /// <summary>
    /// Mirrors HashPassword. TelemetryNames.Spans.PasswordVerify used to be declared and
    /// never used, so the ~150-600ms PBKDF2 verify was an unattributed gap inside the
    /// auth span while the equally expensive hash on the register path was fully
    /// instrumented.
    /// </summary>
    private bool VerifyPassword(string password, string passwordHash)
    {
        using var op = OperationTelemetry.Start(
            activitySource, TelemetryNames.Spans.PasswordVerify, authMetrics.PasswordVerify, AuthErrorTypes.Authentication);

        op.SetTag(TelemetryNames.Attributes.HashAlgorithm, TelemetryNames.Values.HashAlgorithm)
          .SetTag(TelemetryNames.Attributes.HashIterations, PasswordHasher.Iterations);

        var verified = PasswordHasher.Verify(password, passwordHash);

        // Ok either way: a wrong password is a successful *verification*, not a failed
        // one — the outcome that matters is recorded on the outer auth span instead.
        op.Complete();
        return verified;
    }
}
