using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Services.Interfaces;
using UrlShortener.ServiceDefaults.Constants;
using UrlShortener.ServiceDefaults.Contracts;
using UrlShortener.ServiceDefaults.Observability;
using UrlShortener.ServiceDefaults.Options;
using UrlShortener.ServiceDefaults.Services;

namespace UrlShortener.Auth.Services;

public sealed class JwtGenerator(
    [FromKeyedServices(KeyedServices.PrivateKey)] RsaSecurityKey signingKey,
    IOptionsMonitor<JwtOptions> optionsMonitor,
    TimeProvider clock,
    ActivitySource activitySource,
    AuthUserMetrics metrics,
    ApplicationDbContext dbContext) : IJwtGenerator
{
    private static readonly JsonWebTokenHandler TokenHandler = new();
    private const int RefreshTokenBytes = 32;

    public Result<AccessToken> Generate(Guid userId)
    {
        using var op = OperationTelemetry.Start(
            activitySource, TelemetryNames.Spans.TokenGeneration,
            metrics.TokenEmission, AuthErrorTypes.Authentication);

        var options = optionsMonitor.CurrentValue;
        var now = clock.GetUtcNow().UtcDateTime;

        // Sortable (v7) so token ids order by issuance in logs and in a future
        // revocation table, without a second timestamp column.
        var tokenId = Guid.CreateVersion7().ToString();

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            // Without jti a token cannot be individually revoked or correlated back to
            // the request that minted it; every access token was previously anonymous.
            new(JwtRegisteredClaimNames.Jti, tokenId)
        };

        var token = TokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = now,
            IssuedAt = now,
            Expires = now.AddMinutes(options.AccessTokenLifetimeMinutes),
            // Matches JwtVerifier.ValidTypes, so an access token cannot be replayed
            // anywhere that expects a different token type.
            TokenType = JwtVerifier.AccessTokenType,
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256)
        });

        if (string.IsNullOrEmpty(token))
        {
            return op.Fail<AccessToken>(
                TelemetryNames.Events.TokenEmissionFailed,
                "There was an error while signing the JWT.",
                new Error(AuthUserErrors.SIGNING_TOKEN_ERROR,
                    "An error occurred while attempting to login. Try again later."));
        }

        op.SetTag(TelemetryNames.Attributes.TokenId, tokenId)
          .SetTag(TelemetryNames.Attributes.TokenExpiresIn, options.AccessTokenLifetimeSeconds);

        // Seconds, per OAuth 2.0 (RFC 6749 §4.2.2) and docs/services/AUTH.md. This used
        // to be minutes flowing straight into AuthUserDto.ExpiresIn, so a 30-minute token
        // advertised itself to the client as expiring in 30 *seconds*.
        return op.Succeed(
            new AccessToken(token, options.AccessTokenLifetimeSeconds, tokenId),
            TelemetryNames.Events.TokenEmitted);
    }

    public Result<RefreshTokenIssue> CreateRefreshToken(Guid userId)
    {
        // Instrumented to the same standard as Generate: previously this opened a span
        // and then emitted no events, no status and no metrics at all.
        using var op = OperationTelemetry.Start(
            activitySource, TelemetryNames.Spans.RefreshTokenGeneration,
            metrics.RefreshTokenEmission, AuthErrorTypes.Authentication);

        var options = optionsMonitor.CurrentValue;
        var now = clock.GetUtcNow();

        var rawToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(RefreshTokenBytes));

        // Only the hash is persisted. A database dump therefore does not yield usable
        // refresh tokens. Plain SHA-256 with no salt is correct *here* precisely because
        // the input is 256 bits of CSPRNG output, not a low-entropy password: there is
        // nothing to brute-force, and lookup by hash must stay a single indexed equality.
        var tokenHash = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        var entity = new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Token = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(options.RefreshTokenLifetimeDays),
            IsRevoked = false
        };

        // Add, not AddAsync: AddAsync exists only for value generators that need to hit
        // the store (HiLo), which this doesn't. And no SaveChangesAsync — the caller owns
        // the unit of work, so a later failure (e.g. signing) leaves no orphan row.
        dbContext.RefreshTokens.Add(entity);

        return op.Succeed(
            new RefreshTokenIssue(rawToken, entity.ExpiresAt, entity.CreatedAt),
            TelemetryNames.Events.RefreshTokenEmitted);
    }
}
