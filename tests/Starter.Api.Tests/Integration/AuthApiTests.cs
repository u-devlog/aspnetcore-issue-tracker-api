using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class AuthApiTests(ApiFactory factory)
{
    [Fact]
    public async Task SwaggerAndTokenRotation()
    {
        using var client = factory.CreateClient();
        var doc = await client.GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("/api/v1/issues", doc);
        Assert.Contains("Bearer", doc);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/users/me")).StatusCode);
        var refreshToken = await Login(client, "test@example.com");
        var profile = await ReadDataAsync(await client.GetAsync("/api/v1/users/me"));
        Assert.False(profile.TryGetProperty("passwordHash", out _));
        const string path = "/api/v1/auth/refresh";
        var responses = await Task.WhenAll(client.PostAsJsonAsync(path, new { refreshToken }),
            client.PostAsJsonAsync(path, new { refreshToken }));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Unauthorized);
        var next = await ReadDataAsync(responses.Single(x => x.IsSuccessStatusCode));
        var body = new { refreshToken = next.GetProperty("refreshToken").GetString() };
        await ReadDataAsync(await client.PostAsJsonAsync("/api/v1/auth/logout", body));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(path, body)).StatusCode);
    }

    [Fact]
    public async Task InvalidPasswordIsRejected()
    {
        using var client = factory.CreateClient();
        await Login(client, "login@example.com");
        var me = await ReadDataAsync(await client.GetAsync("/api/v1/users/me"));
        var email = me.GetProperty("email").GetString()!.ToUpperInvariant();
        var login = new { email, password = "Incorrect123" };
        var failed = await client.PostAsJsonAsync("/api/v1/auth/login", login);
        Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        await ReadDataAsync(await client.PostAsJsonAsync("/api/v1/auth/login", login with { password = "Example123!" }));
    }
}
