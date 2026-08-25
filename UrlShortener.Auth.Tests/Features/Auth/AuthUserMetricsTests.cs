using System.Diagnostics.Metrics;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.Auth;
using Xunit;

namespace UrlShortener.Auth.Tests.Features.Auth;

/// <summary>Mirrors RegisterUserMetricsTests — same instrument shapes, separate feature.</summary>
public class AuthUserMetricsTests
{
    private static (AuthUserMetrics Metrics, Meter Meter) CreateSut()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        var provider = services.BuildServiceProvider();
        var meterFactory = provider.GetRequiredService<IMeterFactory>();

        var metrics = new AuthUserMetrics(meterFactory);
        var meter = meterFactory.Create(TelemetryNames.ServiceName);
        return (metrics, meter);
    }

    [Fact]
    public void Authentication_RecordDuration_WhenSucceeds_RecordsWithoutErrorTypeTag()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.AuthenticationDuration);

        metrics.Authentication.RecordDuration(0.2);

        var measurement = collector.LastMeasurement;
        measurement.Should().NotBeNull();
        measurement!.Value.Should().Be(0.2);
        measurement.Tags.Should().NotContainKey(TelemetryNames.Attributes.ErrorType);
    }

    [Fact]
    public void Authentication_RecordDuration_WhenFails_RecordsWithErrorTypeTag()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.AuthenticationDuration);

        metrics.Authentication.RecordDuration(0.1, "INVALID_CREDENTIALS");

        collector.LastMeasurement!.Tags[TelemetryNames.Attributes.ErrorType].Should().Be("INVALID_CREDENTIALS");
    }

    [Fact]
    public void Authentication_RecordError_WhenCalledForEachError_IncrementsCounterOnce()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<long>(meter, TelemetryNames.Metrics.AuthValidationErrors);

        metrics.Authentication.RecordError("EMAIL_REQUIRED");
        metrics.Authentication.RecordError("PASSWORD_REQUIRED");

        var snapshot = collector.GetMeasurementSnapshot();
        snapshot.Should().HaveCount(2);
    }

    [Fact]
    public void PasswordVerify_Duration_UsesSecondsAsUnit()
    {
        var (_, meter) = CreateSut();
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.PasswordVerifyDuration);

        collector.Instrument!.Unit.Should().Be(TelemetryNames.Units.Seconds);
    }

    [Fact]
    public void TokenEmission_RecordDuration_Records()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.TokenEmissionDuration);

        metrics.TokenEmission.RecordDuration(0.002);

        collector.LastMeasurement!.Value.Should().Be(0.002);
    }

    [Fact]
    public void RefreshTokenEmission_RecordDuration_Records()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.RefreshTokenEmissionDuration);

        metrics.RefreshTokenEmission.RecordDuration(0.001);

        collector.LastMeasurement!.Value.Should().Be(0.001);
    }
}
