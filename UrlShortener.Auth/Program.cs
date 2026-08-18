using Asp.Versioning;
using Serilog;
using Serilog.Events;
using UrlShortener.Auth.Constants;

Log.Logger = new LoggerConfiguration().CreateBootstrapLogger();

try{
    Log.Information("Starting application...");
    var builder = WebApplication.CreateBuilder(args);

    // Add services to the container.
    // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
    builder.Services
        .AddUtils()
        .AddEndpoints(typeof(Program).Assembly)
        .AddApiVersioning()
        .AddObservability(builder.Configuration)
        .AddServices()
        .AddOptions()
        .AddDatabase(builder.Configuration)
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
            if (httpContext.Request.Path.StartsWithSegments("/health"))
            {
                return LogEventLevel.Verbose;
            }

            return elapsed > 1000 ? LogEventLevel.Warning : LogEventLevel.Information;
        };
    }); 

    app.UseHttpsRedirection();

    var versionSet = app.NewApiVersionSet()
        .HasApiVersion(new ApiVersion(ApiRoutes.CurrentVersion))
        .Build();

    var authGroup = app
        .MapGroup(ApiRoutes.AuthGroup)
        .WithApiVersionSet(versionSet);

    app.MapEndpoints(authGroup);

    app.Run();
}
catch(Exception ex)
{
    Log.Fatal("Server terminated unexpectedly: {@Exception}", ex);
}
finally
{
    await Log.CloseAndFlushAsync();
}