namespace UrlShortener.Auth.Constants;

public static class ApiRoutes
{
    public const int CurrentVersion = 1;
    public const string AuthGroup = "/api/v{version:apiVersion}/auth";

    public static class Auth
    {
        public const string Register = "/register";
    }
}
