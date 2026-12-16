using Starter.Api.DTOs.Auth;

namespace Starter.Api.Services.Interfaces;

public interface ITokenService
{
    TokenResponse Create(Guid owner, DateTime now);
    string Hash(string token);
}
