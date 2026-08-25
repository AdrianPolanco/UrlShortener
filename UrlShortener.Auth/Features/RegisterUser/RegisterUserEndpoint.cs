using Microsoft.AspNetCore.Http.HttpResults;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Contracts;
using UrlShortener.Auth.Services.Interfaces;
using UrlShortener.ServiceDefaults.Contracts;

namespace UrlShortener.Auth.Features.RegisterUser;

public record RegisterUserRequest(string Name, string Email, string Password);
public class RegisterUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(ApiRoutes.Auth.Register,
        async Task<
                Results<Created<Result<string>>,
                BadRequest<Result<string>>,
                Conflict<Result<string>>>> (
            RegisterUserRequest request,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            var result = await authService.RegisterAsync(request, cancellationToken);

            // No Location target yet: there is no GET-by-id user resource or
            // /login endpoint to point to. Add one once either exists.
            if (result.IsSuccess) return TypedResults.Created((string?)null, result);

            if (result.Errors.Any(e => e.Code == UserRegistrerErrors.USER_ALREADY_EXISTING))
                return TypedResults.Conflict(result);

            return TypedResults.BadRequest(result);
        })
            .MapToApiVersion(ApiRoutes.CurrentVersion)
            .WithTags("Auth")
            .WithSummary("Register user")
            .WithDescription("Registers a user in the database after validating the data and enables the login with that user.")
            .Produces<Result<string>>(StatusCodes.Status201Created)
            .Produces<Result<string>>(StatusCodes.Status409Conflict)
            .Produces<Result<string>>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status500InternalServerError)
            .Produces(StatusCodes.Status503ServiceUnavailable);
    }
}