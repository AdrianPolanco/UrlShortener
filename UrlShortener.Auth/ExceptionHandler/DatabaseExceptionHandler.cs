using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

namespace UrlShortener.Auth.ExceptionHandler;

public class DatabaseExceptionHandler(
    ILogger<DatabaseExceptionHandler> logger,
    IProblemDetailsService problemDetailsService)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if(exception is not PostgresException postgresException)
            return false;

        var statusCode = postgresException.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => StatusCodes.Status409Conflict,
            PostgresErrorCodes.SerializationFailure 
            or PostgresErrorCodes.ConnectionFailure
            or PostgresErrorCodes.DeadlockDetected => StatusCodes.Status503ServiceUnavailable,
            _ => 0
        };

        if(statusCode == 0) return false;

        logger.LogError(
            "Handled exception. Exception={@Exception}. TraceId={TraceId}. StatusCode={StatusCode}", 
            exception, 
            httpContext.TraceIdentifier,
            statusCode
        );

        httpContext.Response.StatusCode = statusCode;

        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new()
            {
                Status = statusCode,
                Detail = "Database operation failed."
            }
        });

        return true;
    }
}