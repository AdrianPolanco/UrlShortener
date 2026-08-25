using System.Diagnostics.Metrics;
using UrlShortener.Auth.Constants;
using UrlShortener.ServiceDefaults.Observability;

namespace UrlShortener.Auth.Helpers;

/// <summary>
/// Kept separate from RegisterUserMetrics and AuthUserMetrics on purpose: PasswordHasher
/// is a static helper reused by both Register (hash) and Login (verify, via
/// AuthUserMetrics.PasswordVerify), so this metric's lifetime isn't tied to either
/// feature.
/// </summary>
public sealed class PasswordHasherMetrics : IOperationMetrics
{
    // Centered on PBKDF2-SHA256 at 600k iterations (~150-600ms depending on hardware).
    private static readonly double[] DurationBucketBoundaries = [0.05, 0.1, 0.2, 0.3, 0.4, 0.5, 0.75, 1, 2];

    private readonly Histogram<double> _hashDuration;

    public PasswordHasherMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(TelemetryNames.ServiceName);

        _hashDuration = meter.CreateHistogram<double>(
            TelemetryNames.Metrics.PasswordHashDuration,
            unit: TelemetryNames.Units.Seconds,
            description: "Duration of PBKDF2 password hashing.",
            advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = DurationBucketBoundaries });
    }

    // errorType is accepted to satisfy IOperationMetrics but unused: hashing has no
    // failure mode representable as an error.type — it either produces a hash or throws,
    // and an exception never reaches this call.
    public void RecordDuration(double elapsedSeconds, string? errorType = null)
        => _hashDuration.Record(
            elapsedSeconds,
            new KeyValuePair<string, object?>(TelemetryNames.Attributes.HashAlgorithm, TelemetryNames.Values.HashAlgorithm),
            new KeyValuePair<string, object?>(TelemetryNames.Attributes.HashIterations, PasswordHasher.Iterations));
}
