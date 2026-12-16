using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Starter.Api.Common.Settings;

namespace Starter.Api.Extensions;

public static class AuthenticationExtensions
{
    public static void AddJwtAuthentication(this IServiceCollection services, IConfiguration config)
    {
        var settings = config.GetSection("Jwt").Get<JwtSettings>() ?? new();
        services.AddSingleton(settings);
        var secret = Convert.FromBase64String(config["Jwt:Key"] ?? "");
        if (secret.Length < 32) throw new InvalidOperationException("Jwt__Key requires 32 random bytes in Base64.");
        var key = new SymmetricSecurityKey(secret);
        services.AddSingleton(key);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new()
            {
                ValidIssuer = settings.Issuer, ValidAudience = settings.Audience, IssuerSigningKey = key,
                ValidateIssuerSigningKey = true, ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
            };
        });
        services.AddAuthorization();
    }
}
