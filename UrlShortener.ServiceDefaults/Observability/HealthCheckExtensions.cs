using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// Maps the two standard health endpoints. Each service still calls
/// `AddHealthChecks()` itself and registers its own checks (e.g.
/// AddDbContextCheck&lt;T&gt;) tagged with ReadyTag — this only owns the routes, so a
/// service with no dependencies to check yet (Redirect, today) can call this without
/// pulling in a database health-check package it doesn't need.
/// </summary>
public static class HealthCheckExtensions
{
    public const string ReadyTag = "ready";

    public static WebApplication MapDefaultHealthChecks(this WebApplication app)
    {
        // Liveness: is the process up? No dependency checks — a slow database should
        // never make an orchestrator kill and restart an otherwise-healthy process.
        app.MapHealthChecks($"{ObservabilityDefaults.HealthPathPrefix}/live", new HealthCheckOptions
        {
            Predicate = _ => false
        });

        // Readiness: can this instance actually serve traffic right now?
        app.MapHealthChecks($"{ObservabilityDefaults.HealthPathPrefix}/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ReadyTag)
        });

        return app;
    }
}
