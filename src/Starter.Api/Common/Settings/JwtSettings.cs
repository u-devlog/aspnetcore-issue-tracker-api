namespace Starter.Api.Common.Settings;

public sealed class JwtSettings
{
    public string Issuer { get; init; } = "starter";
    public string Audience { get; init; } = "starter-api";
    public int AccessMinutes { get; init; } = 15;
    public int RefreshDays { get; init; } = 7;
}
