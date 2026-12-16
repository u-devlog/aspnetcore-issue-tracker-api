using Starter.Api.Enums;

namespace Starter.Api.DTOs.Users;

public sealed record ChangeRoleRequest(UserRole? Role);
