using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;
using Starter.Api.DTOs.Users;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Services;

public sealed class UserService(AppDbContext db) : IUserService
{
    public async Task ChangeRoleAsync(Guid id, Enums.UserRole role)
    {
        var user = await db.Users.FindAsync(id) ?? throw new Common.Exceptions.NotFoundException();
        user.Role = role;
        await db.SaveChangesAsync();
    }

    public async Task<UserResponse> GetAsync(Guid id) =>
        await db.Users.Where(x => x.Id == id)
            .Select(x => new UserResponse(x.Id, x.Email, x.Name, x.CreatedAt, x.Role))
            .SingleOrDefaultAsync() ?? throw new UnauthorizedAccessException();
}
