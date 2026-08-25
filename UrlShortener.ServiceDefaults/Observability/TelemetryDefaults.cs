namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// The cross-service half of each service's TelemetryNames: OTel semantic-convention
/// keys and cardinality-guard values that must read identically everywhere, as opposed
/// to span/event/metric names, which stay per-service (see e.g.
/// UrlShortener.Auth.Constants.TelemetryNames). Each service's TelemetryNames re-points
/// its own Attributes/Units/Values constants at these rather than duplicating the
/// literals, so a dashboard query on "error.type" never has to know which service it's
/// looking at.
/// </summary>
public static class TelemetryDefaults
{
    public static class Attributes
    {
        /// <summary>OTel semantic convention: present on failure, absent on success.</summary>
        public const string ErrorType = "error.type";

        /// <summary>Prefix for per-error span tags emitted by OperationTelemetry.</summary>
        public const string ErrorCodePrefix = "error.";
    }

    public static class Units
    {
        public const string Seconds = "s";
        public const string Error = "{error}";
    }

    public static class Values
    {
        /// <summary>
        /// error.type fallback for any code outside a feature's allowlist. This is the
        /// cardinality guard: an unregistered code collapses here instead of minting a
        /// new metric series.
        /// </summary>
        public const string UnknownErrorType = "_OTHER";
    }
}
