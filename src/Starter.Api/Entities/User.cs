using Starter.Api.Enums;

namespace Starter.Api.Entities;

public sealed class User
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Email { get; init; }
    public string PasswordHash { get; set; } = "";
    public required string Name { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public UserRole Role { get; set; } = UserRole.USER;
    public string? RefreshHash { get; set; }
    public DateTime? RefreshExpires { get; set; }
}
