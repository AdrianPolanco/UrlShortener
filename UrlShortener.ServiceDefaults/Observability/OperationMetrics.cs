using System.Diagnostics.Metrics;

namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// The minimum an OperationTelemetry scope needs from a feature's metrics: record the
/// operation's duration, tagged with error.type on failure and untagged on success. The
/// histogram's *_count series then doubles as the outcome counter, which is why there is
/// no separate success/failure counter anywhere that uses this.
/// </summary>
public interface IOperationMetrics
{
    void RecordDuration(double elapsedSeconds, string? errorType = null);
}

/// <summary>
/// Extends IOperationMetrics for operations that can fail several rules at once
/// (validation). The duration histogram can only carry one error.type per request; this
/// counts each violated rule individually. Operations with no such dimension (password
/// hashing, token signing) implement only IOperationMetrics, and OperationTelemetry
/// skips per-error counting for them rather than forcing a no-op implementation.
/// </summary>
public interface IOperationErrorMetrics : IOperationMetrics
{
    void RecordError(string errorType);
}

/// <summary>
/// Ready-made IOperationMetrics over a Histogram plus an optional error Counter, so a
/// feature's metrics class can expose one facet per operation instead of inventing a
/// bespoke method name per instrument.
/// </summary>
public sealed class OperationMetric(Histogram<double> duration, Counter<long>? errors = null)
    : IOperationErrorMetrics
{
    public void RecordDuration(double elapsedSeconds, string? errorType = null)
    {
        if (errorType is null)
        {
            duration.Record(elapsedSeconds);
            return;
        }

        duration.Record(
            elapsedSeconds,
            new KeyValuePair<string, object?>(TelemetryDefaults.Attributes.ErrorType, errorType));
    }

    public void RecordError(string errorType)
        => errors?.Add(1, new KeyValuePair<string, object?>(TelemetryDefaults.Attributes.ErrorType, errorType));
}
