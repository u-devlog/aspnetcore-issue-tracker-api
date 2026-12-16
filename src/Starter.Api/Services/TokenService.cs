using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Starter.Api.Common.Settings;
using Starter.Api.DTOs.Auth;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Services;

public sealed class TokenService(SymmetricSecurityKey key, JwtSettings settings) : ITokenService
{
    public string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public TokenResponse Create(Guid owner, DateTime now)
    {
        var refresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var expires = now.AddMinutes(settings.AccessMinutes);
        var jwt = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [new Claim("sub", owner.ToString()), new Claim("jti", Guid.NewGuid().ToString())],
            now, expires, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new TokenResponse(new JwtSecurityTokenHandler().WriteToken(jwt), refresh, expires);
    }
}
