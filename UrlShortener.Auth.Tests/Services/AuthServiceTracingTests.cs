using System.Diagnostics;
using System.Diagnostics.Metrics;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Features.RegisterUser;
using UrlShortener.Auth.Helpers;
using UrlShortener.Auth.Services;
using UrlShortener.Auth.Services.Interfaces;
using UrlShortener.ServiceDefaults.Contracts;
using Xunit;

namespace UrlShortener.Auth.Tests.Services;

/// <summary>
/// Verifies AuthService's span/event/status output via a real ActivityListener rather
/// than mocking ActivitySource — Activity is a sealed, heavily static-state BCL type
/// that isn't meaningfully mockable, and this is the same mechanism the OTel SDK itself
/// uses to subscribe, so it exercises the real emission path.
/// </summary>
public sealed class AuthServiceTracingTests : IDisposable
{
    /// <summary>
    /// A canned IJwtGenerator so this stays a pure unit test: the real JwtGenerator needs
    /// an RsaSecurityKey loaded from a PEM file on disk, which is exercised separately by
    /// JwtGeneratorTests.
    /// </summary>
    private sealed class FakeJwtGenerator : IJwtGenerator
    {
        public bool FailGenerate { get; set; }
        public bool FailRefresh { get; set; }

        public Result<AccessToken> Generate(Guid userId) => FailGenerate
            ? Result<AccessToken>.Failure(new Error(AuthUserErrors.SIGNING_TOKEN_ERROR, "boom"))
            : Result<AccessToken>.Success(new AccessToken("fake-access-token", 1800, Guid.NewGuid().ToString()));

        public Result<RefreshTokenIssue> CreateRefreshToken(Guid userId) => FailRefresh
            ? Result<RefreshTokenIssue>.Failure(new Error(AuthUserErrors.REFRESH_TOKEN_ERROR, "boom"))
            : Result<RefreshTokenIssue>.Success(new RefreshTokenIssue(
                "fake-refresh-token", DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow));
    }

    private readonly ActivitySource _activitySource = new(TelemetryNames.ServiceName);
    private readonly ActivityListener _listener;
    private readonly List<Activity> _activities = [];
    private readonly ApplicationDbContext _dbContext;
    private readonly FakeJwtGenerator _jwtGenerator = new();
    private readonly AuthService _sut;

    public AuthServiceTracingTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == TelemetryNames.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _activities.Add
        };
        ActivitySource.AddActivityListener(_listener);

        _dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        var services = new ServiceCollection();
        services.AddMetrics();
        var meterFactory = services.BuildServiceProvider().GetRequiredService<IMeterFactory>();

        _sut = new AuthService(
            _activitySource,
            _dbContext,
            new RegisterUserValidator(),
            new AuthUserValidator(),
            new RegisterUserMetrics(meterFactory),
            new AuthUserMetrics(meterFactory),
            new PasswordHasherMetrics(meterFactory),
            _jwtGenerator,
            NullLogger<AuthService>.Instance);
    }

    [Fact]
    public async Task RegisterAsync_WhenValidationFails_SetsErrorStatusAndTag()
    {
        var request = new RegisterUserRequest("", "not-an-email", "weak");

        await _sut.RegisterAsync(request, CancellationToken.None);

        var span = _activities.Should().ContainSingle(a => a.OperationName == TelemetryNames.Spans.RegisterUser).Subject;
        span.Status.Should().Be(ActivityStatusCode.Error);
        span.TagObjects.Should().Contain(t => t.Key == TelemetryNames.Attributes.ErrorType);
        span.Events.Should().Contain(e => e.Name == TelemetryNames.Events.UserRegisterValidationFailed);
    }

    [Fact]
    public async Task RegisterAsync_WhenSucceeds_EmitsPasswordHashChildSpanAndOkStatus()
    {
        var request = new RegisterUserRequest("Ada Lovelace", "ada@example.com", "Str0ng!Pass");

        var result = await _sut.RegisterAsync(request, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();

        var registerSpan = _activities.Should().ContainSingle(a => a.OperationName == TelemetryNames.Spans.RegisterUser).Subject;
        registerSpan.Status.Should().Be(ActivityStatusCode.Ok);
        registerSpan.TagObjects.Should().Contain(t => t.Key == TelemetryNames.Attributes.UserId);
        registerSpan.Events.Should().Contain(e => e.Name == TelemetryNames.Events.Success);

        var hashSpan = _activities.Should().ContainSingle(a => a.OperationName == TelemetryNames.Spans.PasswordHash).Subject;
        hashSpan.ParentId.Should().Be(registerSpan.Id);
        hashSpan.TagObjects.Should().Contain(t =>
            t.Key == TelemetryNames.Attributes.HashAlgorithm && Equals(t.Value, TelemetryNames.Values.HashAlgorithm));
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailAlreadyExists_SetsErrorStatusWithDuplicateEmailErrorType()
    {
        _dbContext.Users.Add(new User { Name = "Existing", Email = "ada@example.com", PasswordHash = "irrelevant" });
        await _dbContext.SaveChangesAsync();

        var request = new RegisterUserRequest("Ada Lovelace", "ada@example.com", "Str0ng!Pass");

        var result = await _sut.RegisterAsync(request, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();

        var span = _activities.Should().ContainSingle(a => a.OperationName == TelemetryNames.Spans.RegisterUser).Subject;
        span.Status.Should().Be(ActivityStatusCode.Error);
        span.TagObjects.Should().Contain(t =>
            t.Key == TelemetryNames.Attributes.ErrorType && Equals(t.Value, "USER_ALREADY_EXISTING"));
    }

    [Fact]
    public async Task AuthenticateAsync_WhenSucceeds_SetsOkStatusRecordsUserIdAndEmitsChildSpans()
    {
        var passwordHash = PasswordHasher.Hash("Str0ng!Pass");
        _dbContext.Users.Add(new User { Name = "Ada", Email = "ada@example.com", PasswordHash = passwordHash });
        await _dbContext.SaveChangesAsync();

        var request = new AuthUserRequest("ada@example.com", "Str0ng!Pass");

        var result = await _sut.AuthenticateAsync(request, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();

        var authSpan = _activities.Should().ContainSingle(a => a.OperationName == TelemetryNames.Spans.AuthUser).Subject;
        authSpan.Status.Should().Be(ActivityStatusCode.Ok);
        authSpan.TagObjects.Should().Contain(t => t.Key == TelemetryNames.Attributes.UserId);
        authSpan.Events.Should().Contain(e => e.Name == TelemetryNames.Events.UserAuthSuccess);

        _activities.Should().Contain(a => a.OperationName == TelemetryNames.Spans.PasswordVerify);
    }

    [Fact]
    public async Task AuthenticateAsync_WhenCredentialsInvalid_RecordsErrorStatusNotOk()
    {
        var request = new AuthUserRequest("nobody@example.com", "whatever-password");

        var result = await _sut.AuthenticateAsync(request, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();

        var authSpan = _activities.Should().ContainSingle(a => a.OperationName == TelemetryNames.Spans.AuthUser).Subject;
        // Regression guard: this path used to call RecordDuration with no error type at
        // all, which meant a failed login was counted as a success in the histogram. The
        // span status is the observable proxy for that here.
        authSpan.Status.Should().Be(ActivityStatusCode.Error);
        authSpan.TagObjects.Should().Contain(t =>
            t.Key == TelemetryNames.Attributes.ErrorType && Equals(t.Value, AuthUserErrors.INVALID_CREDENTIALS));
    }

    public void Dispose()
    {
        _listener.Dispose();
        _activitySource.Dispose();
        _dbContext.Dispose();
    }
}
