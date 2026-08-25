using Asp.Versioning;
using Serilog;
using Serilog.Events;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Extensions;
using UrlShortener.ServiceDefaults.Extensions;
using UrlShortener.ServiceDefaults.Observability;

Log.Logger = new LoggerConfiguration().CreateBootstrapLogger();

try
{
    Log.Information("Starting application...");
    var builder = WebApplication.CreateBuilder(args);

    // Add services to the container.
    // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi

    builder.Services
        .AddJwtSigning()
        .AddJwtVerification()
        .AddUtils()
        .AddEndpoints(typeof(Program).Assembly)
        .AddAuthApiVersioning()
        .AddObservability(builder.Configuration, builder.Environment)
        .AddServices()
        .AddDatabase(builder.Configuration)
        .AddHealth()
        .AddOpenApi();

    var app = builder.Build();

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    /*Use Exception Handler here so handler can catch any exception produced by later
    middlewares*/
    app.UseExceptionHandler();
    app.UseSerilogRequestLogging((options) =>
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

    // Registered by AddJwtVerification. Previously absent, which meant an [Authorize]
    // attribute on any future endpoint would have silently done nothing.
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapDefaultHealthChecks();

    var versionSet = app.NewApiVersionSet()
        .HasApiVersion(new ApiVersion(ApiRoutes.CurrentVersion))
        .Build();

    var authGroup = app
        .MapGroup(ApiRoutes.AuthGroup)
        .WithApiVersionSet(versionSet);

    app.MapEndpoints(authGroup);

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

// Exposes the top-level statements' generated Program class so
// WebApplicationFactory<Program> can host this app in integration tests.
public partial class Program { }