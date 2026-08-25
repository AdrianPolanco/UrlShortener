using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using UrlShortener.Auth.Constants;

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

        // AddAspNetCoreInstrumentation's RecordException only sees exceptions that
        // escape the pipeline — app.UseExceptionHandler() catches this one first, so
        // without this the span would close green with a 500 status and no exception
        // event. Activity.Current here is the ASP.NET Core hosting span: IExceptionHandler
        // runs inside that middleware, before it closes.
        var activity = Activity.Current;
        activity?.AddException(exception);
        activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity?.SetTag(TelemetryNames.Attributes.ErrorType, exception.GetType().FullName);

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