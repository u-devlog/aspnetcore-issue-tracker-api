using Starter.Api.DTOs.Users;

namespace Starter.Api.Services.Interfaces;

public interface IUserService
{
    Task<List<AssigneeResponse>> SearchAsync(Guid viewer, string? keyword);
    Task<UserResponse> GetAsync(Guid id);
    Task ChangeRoleAsync(Guid id, Enums.UserRole role);
}
