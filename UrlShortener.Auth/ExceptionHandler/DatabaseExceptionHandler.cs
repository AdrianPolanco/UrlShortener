using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;
using UrlShortener.Auth.Constants;

namespace UrlShortener.Auth.ExceptionHandler;

public class DatabaseExceptionHandler(
    ILogger<DatabaseExceptionHandler> logger,
    IProblemDetailsService problemDetailsService)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not PostgresException postgresException)
            return false;

        var statusCode = postgresException.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => StatusCodes.Status409Conflict,
            PostgresErrorCodes.SerializationFailure
            or PostgresErrorCodes.ConnectionFailure
            or PostgresErrorCodes.DeadlockDetected => StatusCodes.Status503ServiceUnavailable,
            _ => 0
        };

        // Below this point the exception is one we handle, so we mark the span
        // ourselves; anything returning false above falls through to
        // ApplicationExceptionHandler, which marks it instead.
        if (statusCode == 0) return false;

        logger.LogError(
            "Handled exception. Exception={@Exception}. TraceId={TraceId}. StatusCode={StatusCode}",
            exception,
            httpContext.TraceIdentifier,
            statusCode
        );

        var activity = Activity.Current;
        activity?.AddException(exception);
        activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
        // SqlState (23505, 40001, ...) is the useful classification here — a bounded
        // set of Postgres error codes, more actionable than the .NET exception type name.
        activity?.SetTag(TelemetryNames.Attributes.ErrorType, postgresException.SqlState);
        activity?.SetTag(TelemetryNames.Attributes.DbSqlState, postgresException.SqlState);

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