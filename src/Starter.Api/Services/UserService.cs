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

    public async Task<List<AssigneeResponse>> SearchAsync(Guid viewer, string? keyword)
    {
        var term = keyword?.Trim().ToLowerInvariant();
        if (term is null || term.Length < 2 || term.Length > 254)
            throw new FluentValidation.ValidationException("Enter 2 to 254 characters.");
        var admin = await db.Users.AnyAsync(u => u.Id == viewer && u.Role == Enums.UserRole.ADMIN);
        var matches = await db.Users.AsNoTracking()
            .Where(u => u.Name.ToLower().Contains(term) || u.Email == term
                || (admin && u.Email.Contains(term)))
            .OrderByDescending(u => u.Email == term).ThenBy(u => u.Name).ThenBy(u => u.Id)
            .Take(10).ToListAsync();
        return matches.Select(u => AssigneeResponse.From(u, viewer, admin)).ToList();
    }

    public async Task<UserResponse> GetAsync(Guid id) =>
        await db.Users.Where(x => x.Id == id)
            .Select(x => new UserResponse(x.Id, x.Email, x.Name, x.CreatedAt, x.Role))
            .SingleOrDefaultAsync() ?? throw new UnauthorizedAccessException();
}
