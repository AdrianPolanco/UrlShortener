namespace UrlShortener.ServiceDefaults.Constants;

/// <summary>
/// DI keys for the RSA key material. Shared, not per-service: the signing service and
/// every verifying service must agree on them, and JwtGenerator resolves the private
/// key under the same key AddJwtSigning registers it with.
/// </summary>
public static class KeyedServices
{
    public const string PublicKey = "jwt-public-key";
    public const string PrivateKey = "jwt-private-key";
}
