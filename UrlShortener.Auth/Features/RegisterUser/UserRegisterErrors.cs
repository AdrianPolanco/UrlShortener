using System.Collections.Frozen;

namespace UrlShortener.Auth.Features.RegisterUser;

public static class UserRegistrerErrors
{
    /// <summary>
    /// The error.type allowlist for this feature. Frozen and read-only — see
    /// AuthUserErrors.Codes for why a mutable public static HashSet was a
    /// metric-cardinality hole.
    /// </summary>
    public static readonly FrozenSet<string> Codes = new[]
    {
        EMAIL_REQUIRED,
        INVALID_EMAIL,
        NAME_REQUIRED,
        PASSWORD_MINIMUM_LENGTH_NOT_MET,
        PASSWORD_MAXIMUM_LENGTH_EXCEDEED,
        PASSWORD_LOWER_CASE_REQUIRED,
        PASSWORD_UPPER_CASE_REQUIRED,
        PASSWORD_NUMBERS_REQUIRED,
        PASSWORD_SPECIAL_CHARACTERS_REQUIRED,
        USER_ALREADY_EXISTING,
        PASSWORD_REQUIRED
    }.ToFrozenSet(StringComparer.Ordinal);

    public const string EMAIL_REQUIRED = "EMAIL_REQUIRED";
    public const string PASSWORD_REQUIRED = "PASSWORD_REQUIRED";
    public const string INVALID_EMAIL = "INVALID_EMAIL";
    public const string NAME_REQUIRED = "NAME_REQUIRED";
    public const string PASSWORD_MINIMUM_LENGTH_NOT_MET = "PASSWORD_MINIMUM_LENGTH_NOT_MET";
    public const string PASSWORD_MAXIMUM_LENGTH_EXCEDEED = "PASSWORD_MAXIMUM_LENGTH_EXCEDEED";
    public const string PASSWORD_LOWER_CASE_REQUIRED = "PASSWORD_LOWER_CASE_REQUIRED";
    public const string PASSWORD_UPPER_CASE_REQUIRED = "PASSWORD_UPPER_CASE_REQUIRED";
    public const string PASSWORD_NUMBERS_REQUIRED = "PASSWORD_NUMBERS_REQUIRED";
    public const string PASSWORD_SPECIAL_CHARACTERS_REQUIRED = "PASSWORD_SPECIAL_CHARACTERS_REQUIRED";
    public const string USER_ALREADY_EXISTING = "USER_ALREADY_EXISTING";
}