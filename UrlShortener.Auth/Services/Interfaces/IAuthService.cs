using UrlShortener.Auth.Features.Auth;
using UrlShortener.Auth.Features.RegisterUser;
using UrlShortener.ServiceDefaults.Contracts;

namespace UrlShortener.Auth.Services.Interfaces;

public interface IAuthService
{
    Task<Result<string>> RegisterAsync(RegisterUserRequest request, CancellationToken cancellationToken);

    Task<Result<AuthUserDto>> AuthenticateAsync(AuthUserRequest request, CancellationToken cancellationToken);
}
