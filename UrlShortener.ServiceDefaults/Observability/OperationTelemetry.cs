using System.Diagnostics;
using UrlShortener.ServiceDefaults.Contracts;

namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// Owns one business operation's telemetry: its span, its stopwatch, and the duration
/// histogram it feeds. Exists to collapse the block that used to appear at every
/// validation/failure branch in a feature's service method — extract per-error reasons,
/// map the primary error type, add the failure event, set error.type, set Error status,
/// count each validation error, record duration *with* the error type, return
/// Result.Failure — into a single Fail() call.
///
/// Why that repetition was a correctness problem, not just noise: hand-written call
/// sites had branches that recorded duration with no error type at all (so a failed
/// request was counted as a success in the histogram), and a success path that recorded
/// no duration whatsoever. Centralising the outcome makes "record duration exactly once,
/// tagged correctly" structurally guaranteed instead of a thing every branch must
/// remember to do.
///
/// A sealed class, not a struct: the scope must track whether an outcome was already
/// recorded, and a mutable struct captured by `using var` is a well-known trap (copies
/// silently diverge). One small allocation per operation is immaterial next to the
/// ~300-500ms PBKDF2 hash or the DB round trip most operations using this also pay.
/// </summary>
public sealed class OperationTelemetry : IDisposable
{
    private readonly Activity? _activity;
    private readonly IOperationMetrics _metrics;
    private readonly IOperationErrorMetrics? _errorMetrics;
    private readonly IErrorTypeMap _errorTypes;
    private readonly long _startedAt;
    private bool _outcomeRecorded;

    private OperationTelemetry(Activity? activity, IOperationMetrics metrics, IErrorTypeMap errorTypes)
    {
        _activity = activity;
        _metrics = metrics;
        _errorMetrics = metrics as IOperationErrorMetrics;
        _errorTypes = errorTypes;
        _startedAt = Stopwatch.GetTimestamp();
    }

    public static OperationTelemetry Start(
        ActivitySource activitySource,
        string spanName,
        IOperationMetrics metrics,
        IErrorTypeMap errorTypes,
        ActivityKind kind = ActivityKind.Internal)
        => new(activitySource.StartActivity(spanName, kind), metrics, errorTypes);

    /// <summary>Escape hatch for span-only concerns; null when nothing is sampling.</summary>
    public Activity? Activity => _activity;

    public double ElapsedSeconds => Stopwatch.GetElapsedTime(_startedAt).TotalSeconds;

    public OperationTelemetry AddEvent(string name)
    {
        _activity?.AddEvent(new ActivityEvent(name));
        return this;
    }

    public OperationTelemetry AddEvent(string name, IEnumerable<KeyValuePair<string, object?>> tags)
    {
        _activity?.AddEvent(new ActivityEvent(name, tags: [.. tags]));
        return this;
    }

    public OperationTelemetry SetTag(string key, object? value)
    {
        _activity?.SetTag(key, value);
        return this;
    }

    /// <summary>
    /// The whole failure block, once. Adds the event tagged with one span attribute per
    /// error code, sets error.type to the primary (first) error's mapped type, sets the
    /// span status to Error, counts each individual error when the metrics support it,
    /// and records the duration tagged with the primary error type.
    /// </summary>
    public Result<T> Fail<T>(string eventName, string statusDescription, HashSet<Error> errors)
    {
        var primary = _errorTypes.ToErrorType(errors.First().Code);

        AddEvent(eventName, ToReasonTags(errors));
        SetTag(TelemetryDefaults.Attributes.ErrorType, primary);
        _activity?.SetStatus(ActivityStatusCode.Error, statusDescription);

        if (_errorMetrics is not null)
        {
            foreach (var error in errors)
            {
                _errorMetrics.RecordError(_errorTypes.ToErrorType(error.Code));
            }
        }

        RecordOutcome(primary);
        return Result<T>.Failure(errors);
    }

    public Result<T> Fail<T>(string eventName, string statusDescription, Error error)
        => Fail<T>(eventName, statusDescription, [error]);

    /// <summary>
    /// Propagates an inner operation's failure without re-counting its individual errors
    /// (the inner scope already did) but still attributing this span and this histogram.
    /// This is what a bare `if (!inner.IsSuccess) return Result&lt;T&gt;.Failure(...)` was
    /// missing: it returned with no telemetry recorded on the outer span at all.
    /// </summary>
    public Result<T> FailFrom<T, TInner>(string eventName, string statusDescription, Result<TInner> inner)
    {
        var errors = inner.Errors.ToHashSet();
        var primary = _errorTypes.ToErrorType(errors.First().Code);

        AddEvent(eventName, ToReasonTags(errors));
        SetTag(TelemetryDefaults.Attributes.ErrorType, primary);
        _activity?.SetStatus(ActivityStatusCode.Error, statusDescription);
        RecordOutcome(primary);

        return Result<T>.Failure(errors);
    }

    public Result<T> Succeed<T>(T data, string eventName)
    {
        Complete(eventName);
        return Result<T>.Success(data);
    }

    /// <summary>Success outcome for operations that don't produce a Result.</summary>
    public void Complete(string? eventName = null)
    {
        if (eventName is not null)
        {
            AddEvent(eventName);
        }

        _activity?.SetStatus(ActivityStatusCode.Ok);
        RecordOutcome(errorType: null);
    }

    private void RecordOutcome(string? errorType)
    {
        if (_outcomeRecorded)
        {
            return;
        }

        _outcomeRecorded = true;
        _metrics.RecordDuration(ElapsedSeconds, errorType);
    }

    /// <summary>
    /// Nothing recorded an outcome — the operation left via an exception or an early
    /// return that forgot to call Fail/Succeed/Complete. Attribute it to the unknown
    /// error type rather than losing the measurement, so the histogram's count still
    /// matches the number of attempts.
    /// </summary>
    public void Dispose()
    {
        if (!_outcomeRecorded)
        {
            RecordOutcome(TelemetryDefaults.Values.UnknownErrorType);
            _activity?.SetStatus(ActivityStatusCode.Error, "Operation ended without recording an outcome.");
        }

        _activity?.Dispose();
    }

    /// <summary>
    /// One span attribute per error: error.{CODE} = description. Descriptions only —
    /// Error.Value is never promoted to a span tag, because it can carry user input
    /// (e.g. an attempted password).
    /// </summary>
    private static IEnumerable<KeyValuePair<string, object?>> ToReasonTags(IEnumerable<Error> errors)
        => errors.Select(e => new KeyValuePair<string, object?>(
            $"{TelemetryDefaults.Attributes.ErrorCodePrefix}{e.Code}", e.Description));
}
