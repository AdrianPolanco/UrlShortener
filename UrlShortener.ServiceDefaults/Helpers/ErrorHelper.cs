using FluentValidation.Results;
using UrlShortener.ServiceDefaults.Contracts;

namespace UrlShortener.ServiceDefaults.Helpers;

public static class ErrorHelper
{
    /// <summary>
    /// Projects FluentValidation failures onto Error. AttemptedValue is deliberately
    /// dropped by default: for a password rule it *is* the raw password, and Error.Value
    /// is serialized straight back to the client and written to logs. Callers that
    /// genuinely need to echo the offending value back (e.g. a duplicate email) opt in
    /// per-failure via <paramref name="includeAttemptedValue"/>.
    /// </summary>
    public static HashSet<Error> NormalizeErrors(
        this IReadOnlyCollection<ValidationFailure> failures,
        HashSet<Error> target,
        Func<ValidationFailure, bool>? includeAttemptedValue = null)
    {
        foreach (var failure in failures)
        {
            var value = includeAttemptedValue?.Invoke(failure) == true
                ? failure.AttemptedValue?.ToString()
                : null;

            target.Add(new Error(failure.ErrorCode, failure.ErrorMessage, value));
        }

        return target;
    }
}
