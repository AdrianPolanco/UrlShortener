using OpenTelemetry.Exporter;
using SerilogOtlpProtocol = Serilog.Sinks.OpenTelemetry.OtlpProtocol;

namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// Explicit mappings from our own OtlpProtocolKind to the two incompatible protocol
/// enums used by the OTel SDK exporter and by the Serilog OTLP sink, so both pipelines
/// stay driven by the same configuration value instead of drifting independently.
/// </summary>
public static class OtlpProtocolMappingExtensions
{
    public static OtlpExportProtocol ToExporterProtocol(this OtlpProtocolKind protocol) => protocol switch
    {
        OtlpProtocolKind.Grpc => OtlpExportProtocol.Grpc,
        OtlpProtocolKind.HttpProtobuf => OtlpExportProtocol.HttpProtobuf,
        _ => throw new ArgumentOutOfRangeException(nameof(protocol), protocol, "Unsupported OTLP protocol.")
    };

    public static SerilogOtlpProtocol ToSerilogProtocol(this OtlpProtocolKind protocol) => protocol switch
    {
        OtlpProtocolKind.Grpc => SerilogOtlpProtocol.Grpc,
        OtlpProtocolKind.HttpProtobuf => SerilogOtlpProtocol.HttpProtobuf,
        _ => throw new ArgumentOutOfRangeException(nameof(protocol), protocol, "Unsupported OTLP protocol.")
    };
}
