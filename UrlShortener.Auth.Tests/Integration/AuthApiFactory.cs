using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using UrlShortener.Auth.Tests.TestSupport;
using Xunit;

namespace UrlShortener.Auth.Tests.Integration;

/// <summary>
/// Hosts the real Auth app against a real, disposable Postgres (Testcontainers) rather
/// than an in-memory provider — per this repo's testing rules, integration tests run
/// against an actual dependency, not a fake standing in for the one under test.
/// The OTLP endpoint is left at its default: nothing here asserts on exported telemetry
/// (that's covered by the unit tests against ActivityListener/MetricCollector), and an
/// unreachable collector just makes the exporter fail silently in the background —
/// it doesn't block the app or the tests.
/// </summary>
public sealed class AuthApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Force host creation now (Services triggers it) so migrations run before any
        // test issues a request.
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AuthDb"] = _postgres.GetConnectionString(),
                // appsettings.json points at "../private_key.pem", relative to the
                // process working directory when run via `dotnet run` from the project
                // folder. Under the test runner the working directory is the test
                // assembly's own output folder, so that relative path resolves to
                // nowhere and JwtOptionsValidator/JwtSigningOptionsValidator would fail
                // host startup — which is exactly those validators doing their job, so
                // the fix here is to point them at the real files, not to bypass them.
                ["Jwt:PrivateKeyPath"] = RepoRootFileLocator.Find("private_key.pem"),
                ["Jwt:PublicKeyPath"] = RepoRootFileLocator.Find("public_key.pem")
            });
        });
    }

    public new async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await base.DisposeAsync();
    }
}
