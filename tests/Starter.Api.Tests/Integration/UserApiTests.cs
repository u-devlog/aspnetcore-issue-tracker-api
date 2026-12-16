using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class UserApiTests(ApiFactory factory)
{
    [Fact]
    public async Task ProfileExcludesSecrets()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/users/me")).StatusCode);
        await Login(client, "user@example.com");
        var me = await ReadDataAsync(await client.GetAsync("/api/v1/users/me"));
        Assert.Equal(new[] { "createdAt", "email", "id", "name", "role" }, me.EnumerateObject().Select(x => x.Name).Order());
    }
}
