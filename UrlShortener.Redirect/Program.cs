using Serilog;
using Serilog.Events;
using UrlShortener.Redirect.Constants;
using UrlShortener.ServiceDefaults.Observability;

Log.Logger = new LoggerConfiguration().CreateBootstrapLogger();

try
{
    Log.Information("Starting application...");
    var builder = WebApplication.CreateBuilder(args);

    // Add services to the container.
    // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
    builder.Services
        .AddDefaultObservability(builder.Configuration, builder.Environment, TelemetryNames.ServiceName)
        .AddOpenApi();

    // No dependencies to check yet — no Redis/Scylla client wired up, so readiness
    // has nothing to verify beyond the process being up.
    builder.Services.AddHealthChecks();

    var app = builder.Build();

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
            diagnosticContext.Set("UserAgent", httpContext.Request.Headers.UserAgent.ToString());
        };

        options.GetLevel = (httpContext, elapsed, ex) =>
        {
            if (httpContext.Request.Path.StartsWithSegments(ObservabilityDefaults.HealthPathPrefix))
            {
                return LogEventLevel.Verbose;
            }

            return elapsed > 1000 ? LogEventLevel.Warning : LogEventLevel.Information;
        };
    });

    app.UseHttpsRedirection();

    app.MapDefaultHealthChecks();

    var summaries = new[]
    {
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    };

    app.MapGet("/weatherforecast", () =>
    {
        var forecast = Enumerable.Range(1, 5).Select(index =>
            new WeatherForecast
            (
                DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                Random.Shared.Next(-20, 55),
                summaries[Random.Shared.Next(summaries.Length)]
            ))
            .ToArray();
        return forecast;
    })
    .WithName("GetWeatherForecast");

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal("Server terminated unexpectedly: {@Exception}", ex);
}
finally
{
    await Log.CloseAndFlushAsync();
}

internal record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

// Exposes the top-level statements' generated Program class so
// WebApplicationFactory<Program> can host this app in integration tests.
public partial class Program { }
