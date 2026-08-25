using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;
using UrlShortener.Auth.Constants;
using Xunit;

namespace UrlShortener.Auth.Tests.Constants;

/// <summary>
/// A cheap guard against typos in span/event/metric names: OTel semantic-convention
/// names are lowercase dot-separated, and a mistyped constant here would otherwise only
/// surface as a silently-missing series in Prometheus or a broken TraceQL query.
/// </summary>
public class TelemetryNamesTests
{
    private static readonly Regex NamePattern = new("^[a-z][a-z0-9_.]*$", RegexOptions.Compiled);

    // Only the nested types that hold structural OTel names (spans, events, attribute
    // keys, metric instrument names). Values and Units hold free-form attribute
    // *values* (e.g. "_OTHER", "PBKDF2-SHA256", "{error}"), which don't follow this
    // format and are intentionally excluded.
    private static readonly Type[] NameHoldingTypes =
    [
        typeof(TelemetryNames.Spans),
        typeof(TelemetryNames.Events),
        typeof(TelemetryNames.Attributes),
        typeof(TelemetryNames.Metrics)
    ];

    public static IEnumerable<object[]> AllStringConstants()
    {
        foreach (var nestedType in NameHoldingTypes)
        {
            foreach (var field in nestedType.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy))
            {
                if (field is { IsLiteral: true, FieldType.FullName: "System.String" })
                {
                    yield return [$"{nestedType.Name}.{field.Name}", (string)field.GetRawConstantValue()!];
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllStringConstants))]
    public void MetricAndSpanNames_MatchSemanticConventionFormat(string constantName, string value)
    {
        NamePattern.IsMatch(value).Should().BeTrue(
            $"{constantName} = \"{value}\" should be lowercase, dot/underscore-separated, per OTel semantic conventions");
    }

    [Fact]
    public void ServiceName_MatchesSemanticConventionFormat()
    {
        // Service name follows PascalCase.Dotted convention (matches the .NET
        // assembly/project name), not the lowercase snake convention used for
        // spans/metrics/attributes, so it's asserted separately.
        TelemetryNames.ServiceName.Should().Be("UrlShortener.Auth");
    }
}
