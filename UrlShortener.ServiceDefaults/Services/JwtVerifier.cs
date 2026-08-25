using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using UrlShortener.ServiceDefaults.Constants;
using UrlShortener.ServiceDefaults.Contracts;
using UrlShortener.ServiceDefaults.Options;

namespace UrlShortener.ServiceDefaults.Services;

/// <summary>
/// The platform's single definition of "this token is acceptable". Used two ways: the
/// JwtBearer handler consumes CreateParameters() for request authentication, and
/// non-HTTP callers (a refresh-token exchange, a background worker) call VerifyAsync
/// directly. Both go through the same TokenValidationParameters, so a hardening change
/// here cannot be applied to one path and forgotten in the other — which is exactly how
/// this platform previously ended up with a hand-rolled TokenValidationParameters that
/// omitted IssuerSigningKey entirely and had ValidAlgorithms commented out, leaving
/// bearer validation open to algorithm confusion (an RS256 token re-signed as HS256,
/// using the — public, therefore attacker-known — RSA public key as the HMAC secret).
/// </summary>
public sealed class JwtVerifier(
    [FromKeyedServices(KeyedServices.PublicKey)] RsaSecurityKey publicKey,
    IOptionsMonitor<JwtOptions> options)
{
    private static readonly JsonWebTokenHandler Handler = new();

    /// <summary>Token type this platform issues and accepts (RFC 9068, `typ` header).</summary>
    public const string AccessTokenType = "at+jwt";

    public const string InvalidTokenCode = "INVALID_TOKEN";

    public TokenValidationParameters CreateParameters() => Build(publicKey, options.CurrentValue);

    public static TokenValidationParameters Build(RsaSecurityKey publicKey, JwtOptions options) => new()
    {
        ValidateIssuer = true,
        ValidIssuer = options.Issuer,

        ValidateAudience = true,
        ValidAudience = options.Audience,

        ValidateIssuerSigningKey = true,
        // Plural, so a second key can be added during rotation without a code change.
        // The handler picks by `kid`; RsaKeyLoader guarantees the kid matches the one
        // the issuer computed for the same key pair.
        IssuerSigningKeys = [publicKey],

        // The single most important line here. Without it the handler accepts whatever
        // `alg` the *token* declares — swap RS256 for HS256 and the RSA public key,
        // which is public by definition, becomes the HMAC secret. This is the classic
        // algorithm-confusion attack.
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],

        // Reject `alg: none` and unsigned/plaintext JWTs outright.
        RequireSignedTokens = true,

        // A token with no `exp` must not be treated as valid forever.
        RequireExpirationTime = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(options.ClockSkewSeconds),

        // Rejects an id token or a refresh JWT presented as an access token.
        ValidTypes = [AccessTokenType],

        // Claims stay named as issued. Without this the legacy inbound-claim mapping
        // rewrites `sub` to the long ClaimTypes.NameIdentifier URI and every downstream
        // service has to know which name it got.
        NameClaimType = JwtRegisteredClaimNames.Sub,
        RoleClaimType = ClaimsIdentity.DefaultRoleClaimType
    };

    /// <summary>
    /// Programmatic verification for non-HTTP callers. Returns a Result rather than
    /// throwing: an invalid token is an expected input, not an exceptional condition.
    /// </summary>
    public async Task<Result<ClaimsPrincipal>> VerifyAsync(string token, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await Handler.ValidateTokenAsync(token, CreateParameters());

        return result.IsValid
            ? Result<ClaimsPrincipal>.Success(new ClaimsPrincipal(result.ClaimsIdentity))
            // Deliberately generic: the library's exception distinguishes "expired" from
            // "bad signature" from "wrong audience", and surfacing that distinction to
            // the caller of a public verification endpoint would be a validation oracle.
            : Result<ClaimsPrincipal>.Failure(new Error(InvalidTokenCode, "The token is not valid."));
    }
}
