namespace Starter.Api.DTOs.Auth;

public sealed record RegisterRequest(string Email, string Password, string Name);
