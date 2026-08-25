namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// Constants shared by every service that calls AddDefaultObservability, so the
/// convention (route prefix, resource attribute keys) stays identical across
/// services even though each service's DI wiring is its own file.
/// </summary>
public static class ObservabilityDefaults
{
    /// <summary>
    /// Health check routes are excluded from tracing under this prefix — a liveness/
    /// readiness prober would otherwise flood Tempo with single-span traces.
    /// </summary>
    public const string HealthPathPrefix = "/health";
}
