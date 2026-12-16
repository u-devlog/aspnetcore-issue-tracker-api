using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Users;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[Route("api/v1/users")]
public sealed class UsersController(IUserService service) : AuthenticatedController
{
    [HttpGet("me")]
    public async Task<ApiResponse<UserResponse>> Me() =>
        new(await service.GetAsync(UserId));
}
