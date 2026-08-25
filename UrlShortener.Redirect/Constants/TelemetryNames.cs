namespace UrlShortener.Redirect.Constants;

/// <summary>
/// Mirrors UrlShortener.Auth.Constants.TelemetryNames in shape (one file per service,
/// same name) — see the note in UrlShortener.ServiceDefaults about duplicating this
/// convention rather than sharing the type. Only ServiceName is populated today: there
/// is no redirect logic yet to name spans, events, or metrics for.
/// </summary>
public static class TelemetryNames
{
    public const string ServiceName = "UrlShortener.Redirect";
}
