using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;
using Starter.Api.Enums;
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
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    // Browsers send WebSocket/SSE tokens in the query string.
                    if (context.HttpContext.Request.Path == Services.NotificationHub.Path &&
                        context.Request.Query.TryGetValue("access_token", out var token) &&
                        !string.IsNullOrEmpty(token))
                        context.Token = token.ToString();
                    return Task.CompletedTask;
                }
            };
            options.TokenValidationParameters = new()
            {
                ValidIssuer = settings.Issuer, ValidAudience = settings.Audience, IssuerSigningKey = key,
                ValidateIssuerSigningKey = true, ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
            };
        });
        services.AddAuthorization(options => options.AddPolicy("AdminOnly", policy =>
            policy.RequireAuthenticatedUser().RequireAssertion(async context =>
            {
                if (context.Resource is not HttpContext http ||
                    !Guid.TryParse(context.User.FindFirst("sub")?.Value, out var id)) return false;

                var db = http.RequestServices.GetRequiredService<AppDbContext>();
                return await db.Users.AnyAsync(x => x.Id == id && x.Role == UserRole.ADMIN);
            })));
    }
}
