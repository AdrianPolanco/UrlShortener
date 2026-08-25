using System.Collections.Frozen;

namespace UrlShortener.Auth.Features.Auth;

public static class AuthUserErrors
{
    /// <summary>
    /// The error.type allowlist for this feature. Frozen and read-only: a mutable public
    /// static HashSet is a metric-cardinality hole any code could widen at runtime, and
    /// the whole point of the allowlist is that it cannot be widened except by editing
    /// this file.
    /// </summary>
    public static readonly FrozenSet<string> Codes = new[]
    {
        EMAIL_REQUIRED,
        PASSWORD_REQUIRED,
        INVALID_EMAIL,
        INVALID_CREDENTIALS,
        SERVICE_UNAVAILABLE,
        // Previously missing from this set, which meant every signing failure reported
        // as _OTHER instead of SIGNING_TOKEN_ERROR.
        SIGNING_TOKEN_ERROR,
        REFRESH_TOKEN_ERROR
    }.ToFrozenSet(StringComparer.Ordinal);

    public const string EMAIL_REQUIRED = "EMAIL_REQUIRED";
    public const string PASSWORD_REQUIRED = "PASSWORD_REQUIRED";
    public const string INVALID_EMAIL = "INVALID_EMAIL";
    public const string INVALID_CREDENTIALS = "INVALID_CREDENTIALS";
    public const string SERVICE_UNAVAILABLE = "SERVICE_UNAVAILABLE";
    public const string SIGNING_TOKEN_ERROR = "SIGNING_TOKEN_ERROR";
    public const string REFRESH_TOKEN_ERROR = "REFRESH_TOKEN_ERROR";
}
