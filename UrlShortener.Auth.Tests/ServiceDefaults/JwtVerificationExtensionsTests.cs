using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UrlShortener.Auth.Tests.TestSupport;
using UrlShortener.ServiceDefaults.Extensions;
using UrlShortener.ServiceDefaults.Services;
using Xunit;

namespace UrlShortener.Auth.Tests.ServiceDefaults;

/// <summary>
/// Proves AddJwtVerification is actually usable by a verify-only service — the concrete
/// scenario Redirect (or any future service that only needs to check tokens) is meant to
/// adopt. Deliberately never calls AddJwtSigning: no Jwt:PrivateKeyPath is configured, so
/// this fails if AddJwtVerification ever comes to require signing key material it has no
/// business needing.
/// </summary>
public class JwtVerificationExtensionsTests
{
    [Fact]
    public void AddJwtVerification_WithoutPrivateKeyConfigured_ResolvesJwtVerifier()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "test-issuer",
                ["Jwt:Audience"] = "test-audience",
                ["Jwt:PublicKeyPath"] = RepoRootFileLocator.Find("public_key.pem")
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddJwtVerification();

        using var provider = services.BuildServiceProvider();

        // Resolving JwtVerifier forces JwtOptions through its registered
        // IValidateOptions<JwtOptions> — this is what proves the base validator (issuer,
        // audience, public key) passes on its own, with no signing key in the picture.
        var verifier = provider.GetRequiredService<JwtVerifier>();

        verifier.Should().NotBeNull();
    }
}
