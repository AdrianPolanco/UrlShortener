using System.Diagnostics.Metrics;
using UrlShortener.Auth.Constants;
using UrlShortener.ServiceDefaults.Observability;

namespace UrlShortener.Auth.Features.Auth;

/// <summary>
/// Business metrics for the authentication flow, deliberately separate from
/// RegisterUserMetrics. They used to be shared, which meant a failed *login* incremented
/// auth.user.registration.duration and auth.user.registration.validation.errors — so the
/// registration dashboards reported failures that never touched registration, and the two
/// flows' latency distributions (register pays PBKDF2 *hash*, login pays PBKDF2 *verify*
/// plus RSA signing plus a refresh-token insert) were averaged into one meaningless
/// histogram.
///
/// Exposed as IOperationMetrics facets rather than a method per instrument, so each
/// OperationTelemetry scope is handed exactly the one instrument it is responsible for
/// and cannot record into a sibling's.
/// </summary>
public sealed class AuthUserMetrics
{
    // Same shape as RegisterUserMetrics' histogram and for the same reason: the flow is
    // dominated by one PBKDF2 pass (~150-600ms), so the SDK's millisecond-oriented
    // defaults would collapse the whole distribution into the first bucket.
    private static readonly double[] AuthenticationBuckets = [0.1, 0.25, 0.5, 0.75, 1, 1.5, 2, 5];

    // PBKDF2-SHA256 verify at 600k iterations — mirrors PasswordHasherMetrics' hash
    // buckets so hash and verify latency are directly comparable on one panel.
    private static readonly double[] VerifyBuckets = [0.05, 0.1, 0.2, 0.3, 0.4, 0.5, 0.75, 1, 2];

    // A single RSA-2048 signature: tens to hundreds of microseconds. Sub-millisecond
    // boundaries, otherwise every measurement lands in bucket zero and the histogram
    // cannot show a regression (e.g. a move to RSA-4096) until it is already a problem.
    private static readonly double[] TokenEmissionBuckets = [0.0005, 0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1];

    // Refresh-token emission is CSPRNG + SHA-256 + an EF change-tracker Add: essentially
    // free, but the span exists so it is attributable when it is not.
    private static readonly double[] RefreshEmissionBuckets = [0.0005, 0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1];

    public AuthUserMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(TelemetryNames.ServiceName);

        var validationErrors = meter.CreateCounter<long>(
            TelemetryNames.Metrics.AuthValidationErrors,
            unit: TelemetryNames.Units.Error,
            description: "Count of individual validation errors raised during authentication, one per rule violated.");

        Authentication = new OperationMetric(
            meter.CreateHistogram<double>(
                TelemetryNames.Metrics.AuthenticationDuration,
                unit: TelemetryNames.Units.Seconds,
                description: "Duration of the end-to-end user authentication operation, from request to response.",
                advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = AuthenticationBuckets }),
            validationErrors);

        PasswordVerify = new OperationMetric(
            meter.CreateHistogram<double>(
                TelemetryNames.Metrics.PasswordVerifyDuration,
                unit: TelemetryNames.Units.Seconds,
                description: "Duration of PBKDF2 password verification.",
                advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = VerifyBuckets }));

        TokenEmission = new OperationMetric(
            meter.CreateHistogram<double>(
                TelemetryNames.Metrics.TokenEmissionDuration,
                unit: TelemetryNames.Units.Seconds,
                description: "Duration of access-token signing.",
                advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = TokenEmissionBuckets }));

        RefreshTokenEmission = new OperationMetric(
            meter.CreateHistogram<double>(
                TelemetryNames.Metrics.RefreshTokenEmissionDuration,
                unit: TelemetryNames.Units.Seconds,
                description: "Duration of refresh-token generation and staging for persistence.",
                advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = RefreshEmissionBuckets }));
    }

    /// <summary>Whole-flow duration; also carries the per-rule validation-error counter.</summary>
    public IOperationErrorMetrics Authentication { get; }

    public IOperationMetrics PasswordVerify { get; }

    public IOperationMetrics TokenEmission { get; }

    public IOperationMetrics RefreshTokenEmission { get; }
}
