using System.Diagnostics;
using FluentAssertions;
using UrlShortener.ServiceDefaults.Contracts;
using UrlShortener.ServiceDefaults.Observability;
using Xunit;

namespace UrlShortener.Auth.Tests.Observability;

/// <summary>
/// Exercises the shared OperationTelemetry scope directly, independent of any one
/// feature — AuthService and JwtGenerator's own tracing tests cover it indirectly, but
/// the outcome-bookkeeping edge cases (double recording, forgetting to record at all)
/// are clearest tested against the type itself.
/// </summary>
public sealed class OperationTelemetryTests : IDisposable
{
    private sealed class FakeMetrics : IOperationErrorMetrics
    {
        public List<(double Elapsed, string? ErrorType)> Durations { get; } = [];
        public List<string> Errors { get; } = [];

        public void RecordDuration(double elapsedSeconds, string? errorType = null) => Durations.Add((elapsedSeconds, errorType));

        public void RecordError(string errorType) => Errors.Add(errorType);
    }

    private sealed class FixedErrorTypeMap(string knownCode, string fallback = "_OTHER") : IErrorTypeMap
    {
        public string ToErrorType(string? code) => code == knownCode ? code : fallback;
    }

    private const string SpanName = "test.operation";
    private const string KnownCode = "KNOWN_CODE";

    private readonly ActivitySource _activitySource = new(nameof(OperationTelemetryTests));
    private readonly ActivityListener _listener;
    private readonly List<Activity> _activities = [];
    private readonly FakeMetrics _metrics = new();
    private readonly FixedErrorTypeMap _errorTypes = new(KnownCode);

    public OperationTelemetryTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == nameof(OperationTelemetryTests),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _activities.Add
        };
        ActivitySource.AddActivityListener(_listener);
    }

    private OperationTelemetry StartOp() => OperationTelemetry.Start(_activitySource, SpanName, _metrics, _errorTypes);

    [Fact]
    public void Fail_RecordsDurationTaggedWithPrimaryErrorType()
    {
        using var op = StartOp();

        op.Fail<string>("evt", "desc", new Error(KnownCode, "boom"));

        _metrics.Durations.Should().ContainSingle(d => d.ErrorType == KnownCode);
    }

    [Fact]
    public void Fail_CountsEachErrorIndividually()
    {
        using var op = StartOp();

        op.Fail<string>("evt", "desc", new HashSet<Error>
        {
            new(KnownCode, "boom-1"),
            new("SOME_OTHER_CODE", "boom-2")
        });

        _metrics.Errors.Should().BeEquivalentTo([KnownCode, "_OTHER"]);
    }

    [Fact]
    public void Fail_DoesNotPromoteErrorValueToSpanTag()
    {
        using (var op = StartOp())
        {
            op.Fail<string>("evt", "desc", new Error(KnownCode, "safe description", "attempted-password-value"));
        }

        var span = _activities.Should().ContainSingle(a => a.OperationName == SpanName).Subject;
        var evt = span.Events.Should().ContainSingle(e => e.Name == "evt").Subject;

        // Only Description reaches the span; Value (which can carry raw user input, e.g.
        // an attempted password) must never appear anywhere on it.
        evt.Tags.Should().Contain(t => t.Key == $"error.{KnownCode}" && Equals(t.Value, "safe description"));
        evt.Tags.Should().NotContain(t => Equals(t.Value, "attempted-password-value"));
        span.TagObjects.Should().NotContain(t => Equals(t.Value, "attempted-password-value"));
    }

    [Fact]
    public void Succeed_RecordsDurationWithoutErrorType()
    {
        using (var op = StartOp())
        {
            op.Succeed("data", "evt");
        }

        _metrics.Durations.Should().ContainSingle(d => d.ErrorType == null);

        var span = _activities.Should().ContainSingle(a => a.OperationName == SpanName).Subject;
        span.Status.Should().Be(ActivityStatusCode.Ok);
    }

    [Fact]
    public void Dispose_WhenNoOutcomeRecorded_RecordsOtherAndErrorStatus()
    {
        using (StartOp())
        {
            // Deliberately never call Fail/Succeed/Complete.
        }

        _metrics.Durations.Should().ContainSingle(d => d.ErrorType == "_OTHER");

        var span = _activities.Should().ContainSingle(a => a.OperationName == SpanName).Subject;
        span.Status.Should().Be(ActivityStatusCode.Error);
    }

    [Fact]
    public void Dispose_AfterOutcome_DoesNotDoubleRecord()
    {
        using (var op = StartOp())
        {
            op.Succeed("data", "evt");
        }

        _metrics.Durations.Should().HaveCount(1);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _activitySource.Dispose();
    }
}
