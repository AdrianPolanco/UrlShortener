using Microsoft.Extensions.Options;

namespace UrlShortener.ServiceDefaults.Options;

/// <summary>
/// Base rules every JWT-aware service needs, regardless of whether it signs or only
/// verifies. Split from the signing rule below so a verify-only service is not forced to
/// configure — and is not tempted to hold — a private key it must never possess.
/// </summary>
public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add($"{nameof(JwtOptions.Issuer)} is required.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failures.Add($"{nameof(JwtOptions.Audience)} is required.");
        }

        if (string.IsNullOrWhiteSpace(options.PublicKeyPath))
        {
            failures.Add($"{nameof(JwtOptions.PublicKeyPath)} is required.");
        }
        else if (!File.Exists(options.PublicKeyPath))
        {
            failures.Add($"{nameof(JwtOptions.PublicKeyPath)} '{options.PublicKeyPath}' does not exist.");
        }

        if (options.AccessTokenLifetimeMinutes <= 0)
        {
            failures.Add($"{nameof(JwtOptions.AccessTokenLifetimeMinutes)} must be greater than zero.");
        }

        if (options.RefreshTokenLifetimeDays <= 0)
        {
            failures.Add($"{nameof(JwtOptions.RefreshTokenLifetimeDays)} must be greater than zero.");
        }

        if (options.ClockSkewSeconds < 0)
        {
            failures.Add($"{nameof(JwtOptions.ClockSkewSeconds)} cannot be negative.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}

/// <summary>Additional rule for the one service that issues tokens.</summary>
public sealed class JwtSigningOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.PrivateKeyPath))
        {
            return ValidateOptionsResult.Fail(
                $"{nameof(JwtOptions.PrivateKeyPath)} is required for a token-issuing service.");
        }

        return File.Exists(options.PrivateKeyPath)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{nameof(JwtOptions.PrivateKeyPath)} '{options.PrivateKeyPath}' does not exist.");
    }
}
