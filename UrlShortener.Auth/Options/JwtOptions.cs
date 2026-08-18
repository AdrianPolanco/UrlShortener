public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public required string Issuer { get; init; }

    public required string Audience { get; init; }

    public int AccessTokenLifetimeMinutes { get; init; }

    public required string PrivateKeyPath { get; init; }

    public required string PublicKeyPath { get; init; }
}