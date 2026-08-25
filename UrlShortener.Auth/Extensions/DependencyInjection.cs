using System.Reflection;
using Asp.Versioning;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Serilog;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Contracts;
using UrlShortener.Auth.ExceptionHandler;
using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Features.RegisterUser;
using UrlShortener.Auth.Helpers;
using UrlShortener.Auth.Services;
using UrlShortener.Auth.Services.Interfaces;
using UrlShortener.ServiceDefaults.Extensions;
using UrlShortener.ServiceDefaults.Observability;

namespace UrlShortener.Auth.Extensions;

public static class DependencyInjection
{
    // Named AddAuthApiVersioning, not AddApiVersioning: this namespace now sits
    // alongside `using Asp.Versioning;` in every consumer, and Asp.Versioning.Http
    // itself ships an IServiceCollection.AddApiVersioning() extension — the two used to
    // coexist only because this class had no namespace and therefore silently won
    // overload resolution. Naming it after what it actually is (Auth's specific version
    // policy) removes the ambiguity instead of relying on that accident.
    public static IServiceCollection AddAuthApiVersioning(this IServiceCollection services)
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

    public static IServiceCollection AddObservability(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddDefaultObservability(
            configuration,
            environment,
            TelemetryNames.ServiceName,
            // Npgsql, not SqlClient (this service talks Postgres) and not EF Core's own
            // instrumentation — running both would double up a span per command, one
            // from each layer, over the same query.
            configureTracing: tracing => tracing.AddNpgsql(),
            configureMetrics: metrics => metrics.AddNpgsqlInstrumentation(_ => { }),
            configureLogging: logging => logging
                .Enrich.WithUserClaims("user_id")
                .Destructure.ByTransforming<RegisterUserRequest>(r => new
                {
                    r.Name,
                    Email = "**REDACTED-EMAIL**",
                    Password = "**REDACTED-PASSWORD**"
                })
                // AuthUserRequest carries a plaintext password like RegisterUserRequest
                // does, but had no policy of its own — the login flow's {@Body} logging
                // (were it ever added) would have written the password straight to Loki.
                .Destructure.ByTransforming<AuthUserRequest>(r => new
                {
                    Email = "**REDACTED-EMAIL**",
                    Password = "**REDACTED-PASSWORD**"
                }));

        return services;
    }

    public static IServiceCollection AddUtils(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.AddProblemDetails();

        return services;
    }

    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddExceptionHandler<DatabaseExceptionHandler>();
        services.AddExceptionHandler<ApplicationExceptionHandler>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IJwtGenerator, JwtGenerator>();
        services.AddSingleton<RegisterUserMetrics>();
        services.AddSingleton<PasswordHasherMetrics>();
        services.AddSingleton<AuthUserMetrics>();
        return services;
    }

    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("AuthDb");
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            options.UseNpgsql(connectionString, o =>
            {
                o.EnableRetryOnFailure();
                o.CommandTimeout(10);
            });
        });

        return services;
    }

    public static IServiceCollection AddHealth(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>("auth-db", tags: [HealthCheckExtensions.ReadyTag]);

        return services;
    }
}
