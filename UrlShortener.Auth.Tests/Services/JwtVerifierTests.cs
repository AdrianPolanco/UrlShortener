using System.Security.Claims;
using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using UrlShortener.Auth.Tests.TestSupport;
using UrlShortener.ServiceDefaults.Options;
using UrlShortener.ServiceDefaults.Services;
using Xunit;

namespace UrlShortener.Auth.Tests.Services;

/// <summary>
/// Covers the reason JwtVerifier exists at all: the previous hand-rolled
/// TokenValidationParameters in Auth's DI wiring omitted IssuerSigningKey and had
/// ValidAlgorithms commented out, leaving bearer validation open to algorithm confusion.
/// WithHs256TokenUsingPublicKeyAsSecret_Fails is that exact attack, reproduced.
/// </summary>
public sealed class JwtVerifierTests : IDisposable
{
    private const string Issuer = "test-issuer";
    private const string Audience = "test-audience";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RsaSecurityKey _key;
    private readonly JwtVerifier _sut;
    private readonly JsonWebTokenHandler _handler = new();

    public JwtVerifierTests()
    {
        _key = new RsaSecurityKey(_rsa) { KeyId = RsaKeyLoader.ComputeKeyId(_rsa) };

        var options = new JwtOptions
        {
            Issuer = Issuer,
            Audience = Audience,
            PublicKeyPath = "unused",
            PrivateKeyPath = null,
            ClockSkewSeconds = 0
        };

        _sut = new JwtVerifier(_key, new StaticOptionsMonitor<JwtOptions>(options));
    }

    private string CreateValidToken(Action<SecurityTokenDescriptor>? mutate = null)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString())]),
            NotBefore = DateTime.UtcNow,
            IssuedAt = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddMinutes(30),
            TokenType = JwtVerifier.AccessTokenType,
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256)
        };

        mutate?.Invoke(descriptor);
        return _handler.CreateToken(descriptor);
    }

    [Fact]
    public async Task VerifyAsync_WithTokenSignedByTheServiceKey_Succeeds()
    {
        var token = CreateValidToken();

        var result = await _sut.VerifyAsync(token);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyAsync_WithHs256TokenUsingPublicKeyAsSecret_Fails()
    {
        // The attack ValidAlgorithms exists to stop: re-sign as HS256 using the RSA
        // public key's exported bytes as the HMAC secret. The public key is, by
        // definition, known to whoever holds the token.
        var publicKeyBytes = _rsa.ExportSubjectPublicKeyInfo();
        var hmacKey = new SymmetricSecurityKey(publicKeyBytes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString())]),
            NotBefore = DateTime.UtcNow,
            IssuedAt = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddMinutes(30),
            TokenType = JwtVerifier.AccessTokenType,
            SigningCredentials = new SigningCredentials(hmacKey, SecurityAlgorithms.HmacSha256)
        };

        var token = _handler.CreateToken(descriptor);

        var result = await _sut.VerifyAsync(token);

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Code == JwtVerifier.InvalidTokenCode);
    }

    [Fact]
    public async Task VerifyAsync_WithWrongAudience_Fails()
    {
        var token = CreateValidToken(d => d.Audience = "someone-else");

        var result = await _sut.VerifyAsync(token);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyAsync_WithExpiredToken_Fails()
    {
        var token = CreateValidToken(d =>
        {
            d.IssuedAt = DateTime.UtcNow.AddHours(-2);
            d.NotBefore = DateTime.UtcNow.AddHours(-2);
            d.Expires = DateTime.UtcNow.AddHours(-1);
        });

        var result = await _sut.VerifyAsync(token);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyAsync_WithMissingTypHeader_Fails()
    {
        var token = CreateValidToken(d => d.TokenType = null);

        var result = await _sut.VerifyAsync(token);

        result.IsSuccess.Should().BeFalse();
    }

    public void Dispose() => _rsa.Dispose();
}
