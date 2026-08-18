
using UrlShortener.Auth.Contracts;
using UrlShortener.Auth.Features.RegisterUser;

namespace UrlShortener.Auth.Services.Interfaces;

public interface IAuthService
{
    public Task<Result<string>> RegisterAsync(RegisterUserRequest request, 
    CancellationToken cancellationToken);
}