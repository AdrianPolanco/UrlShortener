using System.Diagnostics.Metrics;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using UrlShortener.Auth.Constants;
using UrlShortener.Auth.Helpers;
using Xunit;

namespace UrlShortener.Auth.Tests.Helpers;

public class PasswordHasherMetricsTests
{
    [Fact]
    public void RecordDuration_TagsAlgorithmAndIterationCount()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        var meterFactory = services.BuildServiceProvider().GetRequiredService<IMeterFactory>();

        var metrics = new PasswordHasherMetrics(meterFactory);
        var meter = meterFactory.Create(TelemetryNames.ServiceName);
        using var collector = new MetricCollector<double>(meter, TelemetryNames.Metrics.PasswordHashDuration);

        metrics.RecordDuration(0.25);

        var measurement = collector.LastMeasurement;
        measurement.Should().NotBeNull();
        measurement!.Value.Should().Be(0.25);
        measurement.Tags[TelemetryNames.Attributes.HashAlgorithm].Should().Be(TelemetryNames.Values.HashAlgorithm);
        measurement.Tags[TelemetryNames.Attributes.HashIterations].Should().Be(PasswordHasher.Iterations);
    }
}
