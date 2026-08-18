using System.Diagnostics;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Grpc.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using UrlShortener.Auth.Constants.Errors;
using UrlShortener.Auth.Contracts;
using UrlShortener.Auth.Services.Interfaces;

namespace UrlShortener.Auth.Features.RegisterUser;

public class RegisterUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        ApiVersionSet apiVersionSet = app.NewApiVersionSet()
            .HasApiVersion(new ApiVersion(1))
            //.HasApiVersion(new ApiVersion(2))
            .ReportApiVersions()
            .Build();

        app.MapPost("/register",
        async Task<
                Results<Created<Result<string>>,
                BadRequest<Result<string>>,
                Conflict<Result<string>>>>(
            RegisterUserRequest request,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            var result = await authService.RegisterAsync(request, cancellationToken);

            if(result.IsSuccess) return TypedResults.Created("/auth/login", result);

            if(result.Errors.Any(e => e.Code == ErrorCodes.UserRegistry.USER_ALREADY_EXISTING))
                return TypedResults.Conflict(result);

            return TypedResults.BadRequest(result);
        })
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(1)
            .WithTags("Users")
            .WithSummary("Register user")
            .WithDescription("Registers a user in the database after validating the data and enables the login with that user.")
            .Produces<Result<string>>(StatusCodes.Status201Created)
            .Produces<Result<string>>(StatusCodes.Status409Conflict)
            .Produces<Result<string>>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status500InternalServerError)
            .Produces(StatusCodes.Status503ServiceUnavailable);
    }
}