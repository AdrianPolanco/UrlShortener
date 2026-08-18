using UrlShortener.Auth.Contracts;

namespace UrlShortener.Auth.Helpers;

public static class ObservabilityHelper
{
    public static IEnumerable<KeyValuePair<string, object?>> ExtractReasons(HashSet<Error> errors)
         => errors.Select(e =>
                 new KeyValuePair<string, object?>($"error.{e.Code}", e.Description));
}