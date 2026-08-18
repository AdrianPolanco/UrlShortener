using Microsoft.AspNetCore.Diagnostics;

namespace UrlShortener.Auth.ExceptionHandler;

public sealed class ApplicationExceptionHandler(
    ILogger<ApplicationExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var statusCode = StatusCodes.Status500InternalServerError;

        logger.LogError(exception, "Unhandled exception. TraceId={TraceId}. StatusCode={StatusCode}",
             httpContext.TraceIdentifier,
             statusCode);

        await problemDetailsService.WriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = new()
                    {
                        Status = 500,
                        Title = "Internal server error.",
                        Detail = "An unexpected error occurred."
                    }
                });

            return true;
    }
}