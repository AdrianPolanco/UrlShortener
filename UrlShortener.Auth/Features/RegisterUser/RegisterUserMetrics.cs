using System.Diagnostics.Metrics;
using UrlShortener.Auth.Constants;
using UrlShortener.ServiceDefaults.Observability;

namespace UrlShortener.Auth.Features.RegisterUser;

/// <summary>
/// Business metrics for the registration flow. A histogram of duration tagged with
/// error.type (absent on success) doubles as the outcome counter — its *_count series
/// already gives success/failure ratios, so there is no separate registrations-total
/// counter to keep in sync with it. The one thing the histogram can't represent is that
/// a single request can fail *multiple* validation rules at once; ValidationErrors
/// exists specifically to count each of those individually.
/// </summary>
public sealed class RegisterUserMetrics : IOperationErrorMetrics
{
    // Dominated by the ~300-500ms PBKDF2 hash; bucket edges chosen around that centre
    // rather than the SDK's millisecond-oriented defaults, which would put a
    // sub-second-denominated histogram entirely in its first bucket.
    private static readonly double[] DurationBucketBoundaries = [0.1, 0.25, 0.5, 0.75, 1, 1.5, 2, 5];

    private readonly Histogram<double> _registrationDuration;
    private readonly Counter<long> _validationErrors;

    public RegisterUserMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(TelemetryNames.ServiceName);

        _registrationDuration = meter.CreateHistogram<double>(
            TelemetryNames.Metrics.RegistrationDuration,
            unit: TelemetryNames.Units.Seconds,
            description: "Duration of the user registration operation, from request to response.",
            advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = DurationBucketBoundaries });

        _validationErrors = meter.CreateCounter<long>(
            TelemetryNames.Metrics.ValidationErrors,
            unit: TelemetryNames.Units.Error,
            description: "Count of individual validation errors raised during registration, one per rule violated.");
    }

    public void RecordDuration(double elapsedSeconds, string? errorType = null)
    {
        if (errorType is null)
        {
            _registrationDuration.Record(elapsedSeconds);
            return;
        }

        _registrationDuration.Record(
            elapsedSeconds,
            new KeyValuePair<string, object?>(TelemetryNames.Attributes.ErrorType, errorType));
    }

    public void RecordValidationError(string errorType)
        => _validationErrors.Add(
            1,
            new KeyValuePair<string, object?>(TelemetryNames.Attributes.ErrorType, errorType));

    // Explicit implementation: RecordValidationError is the name that reads best at this
    // feature's own call sites and in RegisterUserMetricsTests; RecordError is what the
    // shared OperationTelemetry scope needs to see through IOperationErrorMetrics.
    void IOperationErrorMetrics.RecordError(string errorType) => RecordValidationError(errorType);
}
