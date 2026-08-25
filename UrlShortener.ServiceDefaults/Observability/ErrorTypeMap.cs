using System.Collections.Frozen;

namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// Bounds error.type cardinality for one feature. Replaces a single global
/// "is this code in the registration allowlist?" check, which silently collapsed every
/// error code belonging to any other feature to the fallback value — an authentication
/// error checked against a registration allowlist will never be a member of it.
/// </summary>
public interface IErrorTypeMap
{
    string ToErrorType(string? code);
}

public sealed class ErrorTypeMap : IErrorTypeMap
{
    private readonly FrozenSet<string> _knownCodes;
    private readonly string _fallback;

    public ErrorTypeMap(IEnumerable<string> knownCodes, string fallback = TelemetryDefaults.Values.UnknownErrorType)
    {
        _knownCodes = knownCodes.ToFrozenSet(StringComparer.Ordinal);
        _fallback = fallback;
    }

    public string ToErrorType(string? code)
        => code is not null && _knownCodes.Contains(code) ? code : _fallback;

    /// <summary>Lets tests assert the allowlist directly rather than probing membership one code at a time.</summary>
    public IReadOnlySet<string> KnownCodes => _knownCodes;
}
