using Starter.Api.Enums;

namespace Starter.Api.DTOs.Users;

public sealed record UserResponse(Guid Id, string Email, string Name, DateTime CreatedAt, UserRole Role);
