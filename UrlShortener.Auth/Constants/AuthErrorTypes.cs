using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Features.RegisterUser;
using UrlShortener.ServiceDefaults.Observability;

namespace UrlShortener.Auth.Constants;

/// <summary>
/// One error.type allowlist per feature. Previously there was a single global mapping
/// that consulted only the registration codes, so every authentication code —
/// INVALID_CREDENTIALS, EMAIL_REQUIRED, SIGNING_TOKEN_ERROR — was reported as _OTHER on
/// the login path, making the auth failure breakdown a single undifferentiated bar.
/// </summary>
public static class AuthErrorTypes
{
    public static readonly IErrorTypeMap Registration = new ErrorTypeMap(UserRegistrerErrors.Codes);
    public static readonly IErrorTypeMap Authentication = new ErrorTypeMap(AuthUserErrors.Codes);
}
