using UrlShortener.Auth.Features.Auth;
using UrlShortener.ServiceDefaults.Contracts;

namespace UrlShortener.Auth.Services.Interfaces;

public interface IJwtGenerator
{
    Result<AccessToken> Generate(Guid userId);

    /// <summary>
    /// Stages a refresh token on the DbContext and returns the raw secret. Deliberately
    /// does not save: the access token, the refresh token, and any future audit row must
    /// commit as one unit of work, owned by the calling service.
    /// </summary>
    Result<RefreshTokenIssue> CreateRefreshToken(Guid userId);
}
