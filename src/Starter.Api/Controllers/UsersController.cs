using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Users;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[Route("api/v1/users")]
public sealed class UsersController(IUserService service) : AuthenticatedController
{
    [Authorize(Policy = "AdminOnly")]
    [HttpPut("{id:guid}/role")]
    public async Task<ApiResponse<bool>> ChangeRole(Guid id, ChangeRoleRequest request)
    {
        if (id == UserId) throw new FluentValidation.ValidationException("Cannot change your own role.");
        if (request.Role is not { } role || !Enum.IsDefined(role))
            throw new FluentValidation.ValidationException("Invalid role.");

        await service.ChangeRoleAsync(id, role);
        return new(true);
    }

    [HttpGet("me")]
    public async Task<ApiResponse<UserResponse>> Me() =>
        new(await service.GetAsync(UserId));
}
