using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using Asp.Versioning;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Contracts;
using UrlShortener.Auth.ExceptionHandler;
using UrlShortener.Auth.Features.RegisterUser;
using UrlShortener.Auth.Services;
using UrlShortener.Auth.Services.Interfaces;

public static class DependencyInjection
{
    public static IServiceCollection AddApiVersioning(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(ApiRoutes.CurrentVersion);
            options.ReportApiVersions = true;
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ApiVersionReader = ApiVersionReader.Combine(
                new UrlSegmentApiVersionReader(),
                new HeaderApiVersionReader("X-Api-Version"));
        });

        return services;
    }
    public static IServiceCollection AddEndpoints(
    this IServiceCollection services,
    Assembly assembly)
    {
        ServiceDescriptor[] serviceDescriptors = assembly
            .DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false } &&
                        type.IsAssignableTo(typeof(IEndpoint)))
            .Select(type => ServiceDescriptor.Transient(typeof(IEndpoint), type))
            .ToArray();

        services.TryAddEnumerable(serviceDescriptors);

        return services;
    }

    public static IApplicationBuilder MapEndpoints(
    this WebApplication app,
    RouteGroupBuilder? routeGroupBuilder = null)
    {
        IEnumerable<IEndpoint> endpoints = app.Services
            .GetRequiredService<IEnumerable<IEndpoint>>();

        IEndpointRouteBuilder builder =
            routeGroupBuilder is null ? app : routeGroupBuilder;

        foreach (IEndpoint endpoint in endpoints)
        {
            endpoint.MapEndpoint(builder);
        }

        return app;
    }


    public static IServiceCollection AddObservability(this IServiceCollection services,
     IConfiguration configuration)
    {
        const string serviceName = "UrlShortener.Auth";

        Sdk.SetDefaultTextMapPropagator(new TraceContextPropagator());
        services.AddSingleton(sp => new ActivitySource(serviceName));
        services.AddSingleton(sp => new Meter(serviceName));
        
        services.AddLogging(configuration).AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(serviceName)
                    .AddSqlClientInstrumentation()
                    .AddAspNetCoreInstrumentation();

                tracing.AddOtlpExporter(exportOptions =>
                {
                    exportOptions.Endpoint = new Uri("http://localhost:4317");
                    exportOptions.Protocol = OtlpExportProtocol.Grpc;
                });
            })
            .WithMetrics(metrics =>
            {

                metrics
                    .AddMeter(serviceName)
                    .AddRuntimeInstrumentation()
                    .AddSqlClientInstrumentation()
                    .AddAspNetCoreInstrumentation();
                
                metrics.AddOtlpExporter(exportOptions =>
                {
                    exportOptions.Endpoint = new Uri("http://localhost:4317");
                    exportOptions.Protocol = OtlpExportProtocol.Grpc;
                });
            });
        
        return services;
    }
    public static IServiceCollection AddUtils(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.AddProblemDetails();
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptionsMonitor<JwtOptions>>();

            var rsa = RSA.Create();

            rsa.ImportFromPem(File.ReadAllText(options.CurrentValue.PrivateKeyPath));

            return rsa;
        });
        return services;
    }

    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddExceptionHandler<DatabaseExceptionHandler>();
        services.AddExceptionHandler<ApplicationExceptionHandler>();
        services.AddScoped<IAuthService, AuthService>();
        return services;
    }

    private static IServiceCollection AddLogging(this IServiceCollection services, 
    IConfiguration configuration)
    {
        services.AddSerilog((lcServices, lc) =>
        {
            lc.ReadFrom.Configuration(configuration)
                .ReadFrom.Services(lcServices)
                .Enrich.WithUserClaims("user_id")
                .Destructure.ByTransforming<RegisterUserRequest>(r => new{ r.Name, Email = "**REDACTED-EMAIL**", Password = "**REDACTED-PASSWORD**"});
        });

        return services;
    }

    public static IServiceCollection AddOptions(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
        .BindConfiguration(JwtOptions.SectionName)
        .ValidateOnStart();

        return services;
    }

    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("AuthDb");
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            options.UseNpgsql(connectionString, o => {
                o.EnableRetryOnFailure();
                o.CommandTimeout(10);
            });
        });

        return services;
    }
}