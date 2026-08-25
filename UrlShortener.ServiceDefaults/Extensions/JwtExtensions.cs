using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UrlShortener.ServiceDefaults.Constants;
using UrlShortener.ServiceDefaults.Options;
using UrlShortener.ServiceDefaults.Services;

namespace UrlShortener.ServiceDefaults.Extensions;

public static class JwtExtensions
{
    /// <summary>
    /// Everything a service needs to *validate* a platform JWT: bound and validated
    /// JwtOptions, the public key as a keyed singleton, JwtVerifier, and the JwtBearer
    /// handler configured from that same verifier.
    ///
    /// Kong validates tokens at the gateway, so this is defence in depth rather than the
    /// primary control — but a service reachable inside the cluster, or during a gateway
    /// misconfiguration, must not be the one place where nothing checks the signature.
    /// </summary>
    public static IServiceCollection AddJwtVerification(
        this IServiceCollection services,
        string authenticationScheme = JwtBearerDefaults.AuthenticationScheme)
    {
        services.AddJwtOptions();

        // Singleton and lazily built: the key material is read from disk once per
        // process, not per request, and never re-read — IOptionsMonitor hot-reload of a
        // *path* would not be honoured here, which is deliberate. Rotating keys is a
        // restart, the same way the OTel pipeline in ObservabilityExtensions is.
        services.AddKeyedSingleton(KeyedServices.PublicKey, (sp, _) =>
            RsaKeyLoader.LoadPublic(sp.GetRequiredService<IOptions<JwtOptions>>().Value.PublicKeyPath));

        services.AddSingleton<JwtVerifier>();

        services.AddAuthentication(authenticationScheme)
                .AddJwtBearer(authenticationScheme, _ => { });

        // Configured through DI rather than inside the AddJwtBearer delegate, because
        // that delegate cannot resolve services — which is exactly why this platform
        // previously ended up with a second, weaker, hand-rolled copy of the validation
        // parameters inline in Auth's own DI wiring.
        services.AddOptions<JwtBearerOptions>(authenticationScheme)
            .Configure<JwtVerifier>((bearer, verifier) =>
            {
                bearer.MapInboundClaims = false;
                bearer.SaveToken = false;
                bearer.TokenValidationParameters = verifier.CreateParameters();
            });

        services.AddAuthorization();

        return services;
    }

    /// <summary>
    /// Issuer-only. Registers the private key for signing. Do NOT call this from a
    /// verifying service: Redirect and friends have no business holding a signing key,
    /// and the absence of this call is what enforces that.
    /// </summary>
    public static IServiceCollection AddJwtSigning(this IServiceCollection services)
    {
        services.AddJwtOptions();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtSigningOptionsValidator>();

        services.AddKeyedSingleton(KeyedServices.PrivateKey, (sp, _) =>
        {
            var options = sp.GetRequiredService<IOptions<JwtOptions>>().Value;

            return RsaKeyLoader.LoadPrivate(options.PrivateKeyPath
                ?? throw new InvalidOperationException(
                    $"{JwtOptions.SectionName}:{nameof(JwtOptions.PrivateKeyPath)} is required for a token-issuing service."));
        });

        return services;
    }

    private static IServiceCollection AddJwtOptions(this IServiceCollection services)
    {
        // TryAdd semantics so a service calling both AddJwtVerification and
        // AddJwtSigning does not register the options binding twice.
        if (services.Any(d => d.ServiceType == typeof(IConfigureOptions<JwtOptions>)))
        {
            return services;
        }

        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        return services;
    }
}
