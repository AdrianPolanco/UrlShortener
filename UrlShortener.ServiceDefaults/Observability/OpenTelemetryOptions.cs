using System.ComponentModel.DataAnnotations;

namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// The wire-level protocol used to talk to the OTLP endpoint. Kept as our own enum
/// because OpenTelemetry.Exporter and SerilogTracing.Sinks.OpenTelemetry each define
/// their own, incompatible protocol enum — this is the single source of truth that
/// both get explicitly mapped from (see OtlpProtocolMappingExtensions).
/// </summary>
public enum OtlpProtocolKind
{
    Grpc,
    HttpProtobuf
}

public sealed class OpenTelemetryOptions
{
    public const string SectionName = "OpenTelemetry";

    /// <summary>
    /// OTLP collector endpoint. Defaults to the local collector's gRPC port for
    /// `dotnet run` on the host. Override via configuration (e.g. the
    /// OpenTelemetry__Endpoint environment variable) when running in a container,
    /// where "localhost" does not resolve to the collector.
    /// </summary>
    public required Uri Endpoint { get; init; }

    public OtlpProtocolKind Protocol { get; init; } = OtlpProtocolKind.Grpc;

    /// <summary>
    /// Groups related services under one resource namespace (service.namespace).
    /// </summary>
    public required string ServiceNamespace { get; init; }

    /// <summary>
    /// Fraction of traces sampled, applied as a ParentBased+TraceIdRatioBased sampler.
    /// 1.0 keeps every trace, which is appropriate for local development.
    /// </summary>
    [Range(0.0, 1.0)]
    public double SamplingRatio { get; init; } = 1.0;
}
