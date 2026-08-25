using System.Diagnostics.Metrics;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Features.RegisterUser;
using Xunit;

namespace UrlShortener.Auth.Tests.Features.RegisterUser;

public class RegisterUserMetricsTests
{
    private static (RegisterUserMetrics Metrics, Meter Meter) CreateSut()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        var provider = services.BuildServiceProvider();
        var meterFactory = provider.GetRequiredService<IMeterFactory>();

        var metrics = new RegisterUserMetrics(meterFactory);
        // IMeterFactory caches by name, so this returns the same Meter instance
        // RegisterUserMetrics created its instruments on.
        var meter = meterFactory.Create(TelemetryNames.ServiceName);
        return (metrics, meter);
    }

    [Fact]
    public void RecordDuration_WhenSucceeds_RecordsWithoutErrorTypeTag()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.RegistrationDuration);

        metrics.RecordDuration(0.42);

        var measurement = collector.LastMeasurement;
        measurement.Should().NotBeNull();
        measurement!.Value.Should().Be(0.42);
        measurement.Tags.Should().NotContainKey(TelemetryNames.Attributes.ErrorType);
    }

    [Fact]
    public void RecordDuration_WhenFails_RecordsWithErrorTypeTag()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.RegistrationDuration);

        metrics.RecordDuration(0.1, "USER_ALREADY_EXISTING");

        var measurement = collector.LastMeasurement;
        measurement.Should().NotBeNull();
        measurement!.Tags[TelemetryNames.Attributes.ErrorType].Should().Be("USER_ALREADY_EXISTING");
    }

    [Fact]
    public void RecordValidationError_WhenCalledForEachError_IncrementsCounterOnce()
    {
        var (metrics, meter) = CreateSut();
        using var collector = new MetricCollector<long>(meter, TelemetryNames.Metrics.ValidationErrors);

        metrics.RecordValidationError("EMAIL_REQUIRED");
        metrics.RecordValidationError("PASSWORD_REQUIRED");
        metrics.RecordValidationError("NAME_REQUIRED");

        var snapshot = collector.GetMeasurementSnapshot();
        snapshot.Should().HaveCount(3);
        snapshot.Select(m => m.Tags[TelemetryNames.Attributes.ErrorType])
            .Should().BeEquivalentTo(["EMAIL_REQUIRED", "PASSWORD_REQUIRED", "NAME_REQUIRED"]);
    }

    [Fact]
    public void Metrics_UseSecondsAsUnit()
    {
        var (_, meter) = CreateSut();
        using var durationCollector = new MetricCollector<double>(meter, TelemetryNames.Metrics.RegistrationDuration);

        durationCollector.Instrument!.Unit.Should().Be(TelemetryNames.Units.Seconds);
    }
}
