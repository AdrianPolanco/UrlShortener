using FluentAssertions;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Features.RegisterUser;
using Xunit;

namespace UrlShortener.Auth.Tests.Constants;

/// <summary>
/// Regression coverage for the bug this refactor fixes: ToErrorType used to consult only
/// the registration allowlist, so every authentication error code silently collapsed to
/// the fallback value. Registration and Authentication are asserted against each other's
/// allowlist too, to prove the two maps are actually independent rather than sharing one
/// underlying set.
/// </summary>
public class AuthErrorTypesTests
{
    [Fact]
    public void Registration_ToErrorType_WithEveryRegistrationCode_ReturnsSameCode()
    {
        foreach (var code in UserRegistrerErrors.Codes)
        {
            AuthErrorTypes.Registration.ToErrorType(code).Should().Be(code);
        }
    }

    [Fact]
    public void Authentication_ToErrorType_WithEveryAuthenticationCode_ReturnsSameCode()
    {
        foreach (var code in AuthUserErrors.Codes)
        {
            AuthErrorTypes.Authentication.ToErrorType(code).Should().Be(code);
        }
    }

    [Fact]
    public void Authentication_ToErrorType_ForAuthenticationCode_DoesNotFallBackToOther()
    {
        // The exact regression: INVALID_CREDENTIALS used to map to _OTHER because
        // ObservabilityHelper.ToErrorType only ever consulted the registration allowlist.
        AuthErrorTypes.Authentication.ToErrorType(AuthUserErrors.INVALID_CREDENTIALS)
            .Should().Be(AuthUserErrors.INVALID_CREDENTIALS);
    }

    [Theory]
    [InlineData("SOME_CODE_NOBODY_REGISTERED")]
    [InlineData("")]
    public void ToErrorType_WithUnknownCode_ReturnsFallback(string code)
    {
        AuthErrorTypes.Authentication.ToErrorType(code).Should().Be(TelemetryNames.Values.UnknownErrorType);
        AuthErrorTypes.Registration.ToErrorType(code).Should().Be(TelemetryNames.Values.UnknownErrorType);
    }

    [Fact]
    public void ToErrorType_WithNullCode_ReturnsFallback()
    {
        AuthErrorTypes.Authentication.ToErrorType(null).Should().Be(TelemetryNames.Values.UnknownErrorType);
    }
}
