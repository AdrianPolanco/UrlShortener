namespace UrlShortener.ServiceDefaults.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public required string Issuer { get; init; }

    public required string Audience { get; init; }

    /// <summary>Every service that verifies tokens needs this.</summary>
    public required string PublicKeyPath { get; init; }

    /// <summary>
    /// Null on verify-only services (e.g. Redirect has no signing key and must not have
    /// one). Not `required`: `required string?` is contradictory — it forces every
    /// service, signing or not, to set a value that is allowed to be null — and was the
    /// source of a null-reference warning where the path was dereferenced unconditionally.
    /// AddJwtSigning validates its presence for the one service that actually issues
    /// tokens.
    /// </summary>
    public string? PrivateKeyPath { get; init; }

    public int AccessTokenLifetimeMinutes { get; init; } = 30;

    public int RefreshTokenLifetimeDays { get; init; } = 30;

    /// <summary>
    /// Zero by default. Non-zero clock skew silently extends every token's effective
    /// lifetime; with every service sharing one infrastructure clock there is nothing to
    /// compensate for.
    /// </summary>
    public int ClockSkewSeconds { get; init; }

    public int AccessTokenLifetimeSeconds => AccessTokenLifetimeMinutes * 60;
}
