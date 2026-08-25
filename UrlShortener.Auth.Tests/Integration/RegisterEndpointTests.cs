using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.RegisterUser;
using Xunit;

namespace UrlShortener.Auth.Tests.Integration;

[Collection(AuthApiCollection.Name)]
public class RegisterEndpointTests(AuthApiFactory factory)
{
    // Result<T> (UrlShortener.Auth.Contracts) only exposes private constructors, so
    // System.Text.Json can't deserialize into it directly — that's a pre-existing gap
    // in the production type, unrelated to observability, so it's worked around here
    // rather than "fixed" as a drive-by change. This mirrors its JSON shape instead.
    private sealed record ResultDto<T>(bool IsSuccess, T? Data, List<ErrorDto> Errors);
    private sealed record ErrorDto(string Code, string Description, string? Value);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Register_WithNewEmail_Returns201()
    {
        var request = new RegisterUserRequest("Ada Lovelace", $"{Guid.NewGuid()}@example.com", "Str0ng!Pass1");

        var response = await _client.PostAsJsonAsync(
            $"/api/v{ApiRoutes.CurrentVersion}/auth{ApiRoutes.Auth.Register}", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<ResultDto<string>>(JsonOptions);
        body!.IsSuccess.Should().BeTrue();
        body.Data.Should().Be(request.Email);
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_Returns409()
    {
        var email = $"{Guid.NewGuid()}@example.com";
        var request = new RegisterUserRequest("Ada Lovelace", email, "Str0ng!Pass1");
        var route = $"/api/v{ApiRoutes.CurrentVersion}/auth{ApiRoutes.Auth.Register}";

        var first = await _client.PostAsJsonAsync(route, request);
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await _client.PostAsJsonAsync(route, request);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await second.Content.ReadFromJsonAsync<ResultDto<string>>(JsonOptions);
        body!.IsSuccess.Should().BeFalse();
        body.Errors.Should().Contain(e => e.Code == "USER_ALREADY_EXISTING");
    }

    [Fact]
    public async Task Register_WithInvalidPassword_Returns400()
    {
        var request = new RegisterUserRequest("Ada Lovelace", $"{Guid.NewGuid()}@example.com", "weak");
        var route = $"/api/v{ApiRoutes.CurrentVersion}/auth{ApiRoutes.Auth.Register}";

        var response = await _client.PostAsJsonAsync(route, request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadFromJsonAsync<ResultDto<string>>(JsonOptions);
        body!.IsSuccess.Should().BeFalse();
        body.Errors.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetHealthLive_Returns200()
    {
        var response = await _client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetHealthReady_WhenDatabaseReachable_Returns200()
    {
        var response = await _client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
