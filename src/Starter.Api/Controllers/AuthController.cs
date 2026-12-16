using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Auth;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[Tags("Authentication")]
public sealed class AuthController(IAuthService service) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType<ApiResponse<RegisterResponse>>(201)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var result = new RegisterResponse(await service.RegisterAsync(request));
        return Created("/api/v1/users/me", new ApiResponse<RegisterResponse>(result));
    }

    [HttpPost("login")]
    public async Task<ApiResponse<TokenResponse>> Login(LoginRequest request) =>
        new(await service.LoginAsync(request));

    [HttpPost("refresh")]
    public async Task<ApiResponse<TokenResponse>> Refresh(RefreshTokenRequest request) =>
        new(await service.RefreshAsync(request));

    [HttpPost("logout")]
    public async Task<ApiResponse<bool>> Logout(RefreshTokenRequest request)
    {
        await service.LogoutAsync(request);
        return new(true);
    }
}
