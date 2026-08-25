using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Services;
using UrlShortener.Auth.Tests.TestSupport;
using UrlShortener.ServiceDefaults.Options;
using UrlShortener.ServiceDefaults.Services;
using Xunit;

namespace UrlShortener.Auth.Tests.Services;

/// <summary>
/// The highest-value coverage in this refactor: it proves the refresh-token bug is
/// actually fixed (the client gets a raw secret, the database only ever sees its hash)
/// rather than just re-testing what the type signatures already imply.
/// </summary>
public sealed class JwtGeneratorTests : IDisposable
{
    private readonly RSA _rsa = RSA.Create(2048);
    private readonly ActivitySource _activitySource = new("JwtGeneratorTests");
    private readonly ApplicationDbContext _dbContext;
    private readonly JwtGenerator _sut;
    private readonly JwtOptions _options;

    public JwtGeneratorTests()
    {
        _options = new JwtOptions
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            PublicKeyPath = "unused",
            PrivateKeyPath = "unused",
            AccessTokenLifetimeMinutes = 30,
            RefreshTokenLifetimeDays = 30,
            ClockSkewSeconds = 0
        };

        _dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        var services = new ServiceCollection();
        services.AddMetrics();
        var meterFactory = services.BuildServiceProvider().GetRequiredService<IMeterFactory>();

        var signingKey = new RsaSecurityKey(_rsa) { KeyId = RsaKeyLoader.ComputeKeyId(_rsa) };

        _sut = new JwtGenerator(
            signingKey,
            new StaticOptionsMonitor<JwtOptions>(_options),
            TimeProvider.System,
            _activitySource,
            new AuthUserMetrics(meterFactory),
            _dbContext);
    }

    [Fact]
    public void CreateRefreshToken_ReturnsRawToken_AndPersistsOnlyItsHash()
    {
        var result = _sut.CreateRefreshToken(Guid.NewGuid());

        result.IsSuccess.Should().BeTrue();
        var raw = result.Data!.Token;

        var persisted = _dbContext.RefreshTokens.Local.Should().ContainSingle().Subject;

        // The core regression: the client-facing value must never equal what lands in
        // the database, and the database value must be exactly that value's hash.
        persisted.Token.Should().NotBe(raw);
        var expectedHash = Base64UrlEncoder.Encode(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(raw)));
        persisted.Token.Should().Be(expectedHash);
    }

    [Fact]
    public void CreateRefreshToken_DoesNotSaveChanges()
    {
        _sut.CreateRefreshToken(Guid.NewGuid());

        // Staged (visible via Local/ChangeTracker) but not yet committed — the caller
        // owns SaveChangesAsync so a later failure in the same unit of work leaves no
        // orphan row.
        _dbContext.ChangeTracker.HasChanges().Should().BeTrue();
        _dbContext.RefreshTokens.Should().BeEmpty(); // querying hits the (still-empty) store, not Local
    }

    [Fact]
    public void Generate_ReturnsExpiresInSeconds()
    {
        var result = _sut.Generate(Guid.NewGuid());

        result.IsSuccess.Should().BeTrue();
        result.Data!.ExpiresInSeconds.Should().Be(_options.AccessTokenLifetimeMinutes * 60);
    }

    [Fact]
    public void Generate_IncludesJtiClaim()
    {
        var result = _sut.Generate(Guid.NewGuid());

        var token = new JsonWebTokenHandler().ReadJsonWebToken(result.Data!.Token);

        token.Id.Should().Be(result.Data.TokenId);
        Guid.TryParse(token.Id, out _).Should().BeTrue();
    }

    [Fact]
    public void Generate_SetsTypHeaderToAtJwt()
    {
        var result = _sut.Generate(Guid.NewGuid());

        var token = new JsonWebTokenHandler().ReadJsonWebToken(result.Data!.Token);

        token.Typ.Should().Be(JwtVerifier.AccessTokenType);
    }

    public void Dispose()
    {
        _activitySource.Dispose();
        _dbContext.Dispose();
        _rsa.Dispose();
    }
}
