using Starter.Api.Entities;

namespace Starter.Api.DTOs.Users;

public record AssigneeResponse(Guid Id, string Name, string Email)
{
    public static AssigneeResponse From(User user, Guid viewer, bool admin) =>
        new(user.Id, user.Name, admin || user.Id == viewer ? user.Email : user.Email[..1] + "***@***");
}
