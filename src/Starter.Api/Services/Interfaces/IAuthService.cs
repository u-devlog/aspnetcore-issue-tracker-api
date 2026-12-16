using Starter.Api.DTOs.Auth;

namespace Starter.Api.Services.Interfaces;

public interface IAuthService
{
    Task<Guid> RegisterAsync(RegisterRequest input);
    Task<TokenResponse> LoginAsync(LoginRequest input);
    Task<TokenResponse> RefreshAsync(RefreshTokenRequest input);
    Task LogoutAsync(RefreshTokenRequest input);
}
