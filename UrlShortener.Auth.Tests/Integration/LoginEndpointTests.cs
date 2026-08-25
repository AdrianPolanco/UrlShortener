using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Features.RegisterUser;
using Xunit;

namespace UrlShortener.Auth.Tests.Integration;

[Collection(AuthApiCollection.Name)]
public class LoginEndpointTests(AuthApiFactory factory)
{
    private sealed record ResultDto<T>(bool IsSuccess, T? Data, List<ErrorDto> Errors);

    private sealed record ErrorDto(string Code, string Description, string? Value);

    private sealed record RefreshTokenDtoJson(string Token, int ExpiresIn, DateTimeOffset CreatedAt);

    private sealed record AuthUserDtoJson(string AccessToken, RefreshTokenDtoJson RefreshToken, string TokenType, int ExpiresIn);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly string RegisterRoute = $"/api/v{ApiRoutes.CurrentVersion}/auth{ApiRoutes.Auth.Register}";
    private static readonly string LoginRoute = $"/api/v{ApiRoutes.CurrentVersion}/auth{ApiRoutes.Auth.Authenticate}";

    private const string Password = "Str0ng!Pass1";

    private readonly HttpClient _client = factory.CreateClient();

    private async Task<string> RegisterNewUserAsync()
    {
        var email = $"{Guid.NewGuid()}@example.com";
        var request = new RegisterUserRequest("Ada Lovelace", email, Password);

        var response = await _client.PostAsJsonAsync(RegisterRoute, request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        return email;
    }

    [Fact]
    public async Task Login_WithValidCredentials_Returns200AndBearerToken()
    {
        var email = await RegisterNewUserAsync();

        var response = await _client.PostAsJsonAsync(LoginRoute, new AuthUserRequest(email, Password));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ResultDto<AuthUserDtoJson>>(JsonOptions);

        body!.IsSuccess.Should().BeTrue();
        body.Data!.TokenType.Should().Be(TokenTypes.Bearer);
        body.Data.AccessToken.Should().NotBeNullOrWhiteSpace();
        body.Data.RefreshToken.Token.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Login_WithUnknownEmail_Returns401()
    {
        var response = await _client.PostAsJsonAsync(
            LoginRoute, new AuthUserRequest($"{Guid.NewGuid()}@example.com", Password));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var email = await RegisterNewUserAsync();

        var response = await _client.PostAsJsonAsync(LoginRoute, new AuthUserRequest(email, "WrongPassword1!"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_ReturnsExpiresInSeconds()
    {
        var email = await RegisterNewUserAsync();

        var response = await _client.PostAsJsonAsync(LoginRoute, new AuthUserRequest(email, Password));

        var body = await response.Content.ReadFromJsonAsync<ResultDto<AuthUserDtoJson>>(JsonOptions);

        // 30 minutes, per appsettings.json's Jwt:AccessTokenLifetimeMinutes — this used
        // to be minutes flowing straight into ExpiresIn (i.e. 30, not 1800).
        body!.Data!.ExpiresIn.Should().Be(1800);
    }

    [Fact]
    public async Task Login_ReturnedRefreshToken_IsNotTheStoredHash()
    {
        var email = await RegisterNewUserAsync();

        var response = await _client.PostAsJsonAsync(LoginRoute, new AuthUserRequest(email, Password));
        var body = await response.Content.ReadFromJsonAsync<ResultDto<AuthUserDtoJson>>(JsonOptions);
        var rawToken = body!.Data!.RefreshToken.Token;

        var expectedHash = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // The row keyed by the hash of what the client received must exist...
        var byHash = await dbContext.RefreshTokens.FirstOrDefaultAsync(t => t.Token == expectedHash);
        byHash.Should().NotBeNull();

        // ...and the raw client-facing value must never itself be a value stored in the
        // database — that was the bug: the hash was handed to the client as the token.
        var byRawValue = await dbContext.RefreshTokens.FirstOrDefaultAsync(t => t.Token == rawToken);
        byRawValue.Should().BeNull();
    }
}
