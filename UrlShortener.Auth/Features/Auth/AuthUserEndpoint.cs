using Microsoft.AspNetCore.Http.HttpResults;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Contracts;
using UrlShortener.Auth.Services.Interfaces;
using UrlShortener.ServiceDefaults.Contracts;

namespace UrlShortener.Auth.Features.Auth;

public record AuthUserRequest(string Email, string Password);

public record AuthUserDto(string AccessToken, RefreshTokenDto RefreshToken, string TokenType, int ExpiresIn);

public class AuthUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(ApiRoutes.Auth.Authenticate,
            async Task<Results<
                Ok<Result<AuthUserDto>>,
                BadRequest<Result<AuthUserDto>>,
                UnauthorizedHttpResult,
                ProblemHttpResult,
                InternalServerError>>(
                AuthUserRequest request,
                IAuthService authService,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await authService.AuthenticateAsync(request, cancellationToken);

                if (result.IsSuccess) return TypedResults.Ok(result);

                if (result.Errors.Any(e => e.Code == AuthUserErrors.INVALID_EMAIL
                    || e.Code == AuthUserErrors.EMAIL_REQUIRED
                    || e.Code == AuthUserErrors.PASSWORD_REQUIRED))
                {
                    return TypedResults.BadRequest(result);
                }

                if (result.Errors.Any(e => e.Code == AuthUserErrors.INVALID_CREDENTIALS))
                {
                    return TypedResults.Unauthorized();
                }

                if (result.Errors.Any(e => e.Code == AuthUserErrors.SERVICE_UNAVAILABLE))
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                        title: AuthUserErrors.SERVICE_UNAVAILABLE,
                        detail: "The service is unavailable. Try again later.");
                }

                // SIGNING_TOKEN_ERROR and REFRESH_TOKEN_ERROR fall through here
                // deliberately: both are server-side failures, so a generic 500 is the
                // correct response either way.
                return TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError,
                    title: "Internal Server Error",
                    detail: "An internal server error occured. Try again later.");
            }
        )
            .MapToApiVersion(ApiRoutes.CurrentVersion)
            .WithTags("Auth")
            .WithSummary("Authenticate user")
            .WithDescription("Authenticates a user by email and password and issues an access token and a refresh token.")
            .Produces<Result<AuthUserDto>>(StatusCodes.Status200OK)
            .Produces<Result<AuthUserDto>>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status500InternalServerError)
            .Produces(StatusCodes.Status503ServiceUnavailable);
    }
}
