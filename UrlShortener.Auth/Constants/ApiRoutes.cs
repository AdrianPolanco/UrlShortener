namespace UrlShortener.Auth.Constants;

public static class ApiRoutes
{
    public const int CurrentVersion = 1;
    public const string AuthGroup = "/api/v{version:apiVersion}/auth";

    public static class Auth
    {
        public const string Register = "/register";

        // Was "/auth", producing the stuttering /api/v1/auth/auth — matches
        // docs/services/AUTH.md, which documented /login correctly all along.
        public const string Authenticate = "/login";
    }

    // Health check routes are owned by UrlShortener.ServiceDefaults.Observability
    // (ObservabilityDefaults.HealthPathPrefix + HealthCheckExtensions.MapDefaultHealthChecks),
    // since the tracing filter that excludes them and the routes themselves need to
    // agree on the same prefix across every service, not just this one.
}
