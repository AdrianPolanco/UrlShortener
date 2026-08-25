namespace UrlShortener.Auth.Features.Auth;

/// <summary>Everything a caller needs about a freshly signed access token.</summary>
public sealed record AccessToken(string Token, int ExpiresInSeconds, string TokenId);

/// <summary>
/// The *raw* refresh token plus its lifetime. Deliberately not the RefreshToken entity:
/// returning the entity leaked Id/UserId/IsRevoked into the API response, and — far
/// worse — the entity's Token property holds the SHA-256 *hash*, so the client was being
/// handed the hash as its credential while the raw secret was discarded. Storing a hash
/// only protects anything if the raw value is what leaves the process and the hash is
/// what stays in the database.
/// </summary>
public sealed record RefreshTokenIssue(string Token, DateTimeOffset ExpiresAt, DateTimeOffset CreatedAt);

/// <summary>Response shape for the refresh token half of a login response.</summary>
public sealed record RefreshTokenDto(string Token, int ExpiresIn, DateTimeOffset CreatedAt);

public static class TokenTypes
{
    public const string Bearer = "Bearer";
}
