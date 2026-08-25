using UrlShortener.ServiceDefaults.Observability;

namespace UrlShortener.Auth.Constants;

/// <summary>
/// Every name this service hands to the OpenTelemetry SDK: the instrumentation scope
/// (ActivitySource/Meter), span names, event names, span/metric attribute keys, and
/// metric instrument names/units. Centralized so nothing gets typed twice and drifts —
/// e.g. a span event name that no longer matches the metric attribute it corresponds to.
/// Attributes/Units/Values that must read identically across every service in the
/// platform are re-pointed at UrlShortener.ServiceDefaults.Observability.TelemetryDefaults
/// rather than duplicated here.
/// </summary>
public static class TelemetryNames
{
    /// <summary>
    /// Name of this service's ActivitySource and Meter, and its resource service.name.
    /// A constant, not configuration: it identifies the binary, not the deployment.
    /// </summary>
    public const string ServiceName = "UrlShortener.Auth";

    public static class Spans
    {
        public const string AuthUser = "user.auth";
        public const string RegisterUser = "user.register";
        public const string PasswordHash = "auth.password.hash";
        public const string PasswordVerify = "auth.password.verify";
        public const string TokenGeneration = "auth.token.emission";
        public const string RefreshTokenGeneration = "auth.token.refresh.emission";
    }

    public static class Events
    {
        public const string UserRegisterValidationFailed = "user.register.validation_failed";
        public const string UserRegisterValidationPassed = "user.register.validation_passed";
        public const string ExistingEmail = "user.register.existing_email";
        public const string PasswordHashed = "user.register.password_hashed";
        public const string Success = "user.register.success";
        public const string UserAuthValidationFailed = "user.auth.validation_failed";
        public const string UserAuthValidationPassed = "user.auth.validation_passed";
        public const string UserNotFound = "user.auth.not_found";
        public const string PasswordVerified = "user.password.verified";
        public const string PasswordVerificationFailed = "user.password.verification_failed";
        public const string TokenEmitted = "user.auth.token.emitted";
        public const string TokenEmissionFailed = "user.auth.token.emission.failed";
        public const string UserAuthSuccess = "user.auth.success";
        public const string RefreshTokenEmitted = "user.auth.token.refresh.emitted";
        public const string RefreshTokenEmissionFailed = "user.auth.token.refresh.emission.failed";
    }

    public static class Attributes
    {
        /// <summary>Semantic-conventions attribute: present on failure, absent on success.</summary>
        public const string ErrorType = TelemetryDefaults.Attributes.ErrorType;
        public const string UserId = "user.id";
        public const string HashAlgorithm = "auth.password.hash.algorithm";
        public const string HashIterations = "auth.password.hash.iterations";
        public const string DbSqlState = "db.response.status_code";

        /// <summary>Span-only. jti of the emitted access token — high cardinality by
        /// design, which is fine on a span and is why it is never used as a metric tag.</summary>
        public const string TokenId = "auth.token.id";
        public const string TokenExpiresIn = "auth.token.expires_in";

        /// <summary>Prefix used by OperationTelemetry for per-error span tags.</summary>
        public const string ErrorCodePrefix = TelemetryDefaults.Attributes.ErrorCodePrefix;
    }

    public static class Metrics
    {
        public const string RegistrationDuration = "auth.user.registration.duration";
        public const string ValidationErrors = "auth.user.registration.validation.errors";
        public const string PasswordHashDuration = "auth.password.hash.duration";

        public const string AuthenticationDuration = "auth.user.authentication.duration";
        public const string AuthValidationErrors = "auth.user.authentication.validation.errors";
        public const string PasswordVerifyDuration = "auth.password.verify.duration";
        public const string TokenEmissionDuration = "auth.user.token.emission.duration";
        public const string RefreshTokenEmissionDuration = "auth.user.token.refresh.emission.duration";
    }

    public static class Units
    {
        public const string Seconds = TelemetryDefaults.Units.Seconds;
        public const string Error = TelemetryDefaults.Units.Error;
    }

    public static class Values
    {
        /// <summary>
        /// error.type fallback for any error code outside a feature's allowlist —
        /// guards metric cardinality against a validator adding a code without
        /// registering it (see UrlShortener.Auth.Constants.AuthErrorTypes).
        /// </summary>
        public const string UnknownErrorType = TelemetryDefaults.Values.UnknownErrorType;
        public const string HashAlgorithm = "PBKDF2-SHA256";
    }
}
