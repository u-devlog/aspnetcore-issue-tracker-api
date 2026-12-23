using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class IssueApiTests(ApiFactory factory)
{
    [Fact]
    public async Task IssueLifecycle()
    {
        using var client = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(client, "author@example.com");
        await Login(other, "reader@example.com");
        const string path = "/api/v1/issues";
        var body = new { title = "Login", type = "BUG", priority = "HIGH", status = "OPEN" };
        var invalid = await client.PostAsJsonAsync(path, body with { status = "UNKNOWN" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var error = await invalid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(error.GetProperty("success").GetBoolean());
        Assert.True(error.TryGetProperty("traceId", out _));
        var row = await ReadDataAsync(await client.PostAsJsonAsync(path, body));
        var url = path + "/" + row.GetProperty("id").GetString();
        await ReadDataAsync(await client.GetAsync(url));
        await ReadDataAsync(await client.PostAsJsonAsync(path, body with { title = "Login UI", priority = "LOW" }));
        await ReadDataAsync(await client.PostAsJsonAsync(path, body with { title = "Other" }));
        var page = await ReadDataAsync(await client.GetAsync(path + "?keyword=login&status=OPEN&type=BUG&pageSize=1&sortBy=priority&sortOrder=desc"));
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal("Login", page.GetProperty("items")[0].GetProperty("title").GetString());
        Assert.Equal(2, (await ReadDataAsync(await client.GetAsync(path + "?priority=HIGH"))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "?page=0")).StatusCode);
        Assert.Equal(0, (await ReadDataAsync(await other.GetAsync(path))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        var changed = await ReadDataAsync(await client.PutAsJsonAsync(url, body with { status = "IN_PROGRESS" }));
        Assert.Equal("IN_PROGRESS", changed.GetProperty("status").GetString());
        await ReadDataAsync(await client.DeleteAsync(url));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task AssigneeCanReadButCannotWrite()
    {
        using var owner = factory.CreateClient();
        using var reader = factory.CreateClient();
        await Login(owner, "owner@example.com");
        await Login(reader, "reader@example.com");
        var me = await ReadDataAsync(await reader.GetAsync("/api/v1/users/me"));
        var body = new { title = "Assigned", assigneeId = me.GetProperty("id").GetGuid(),
            type = "TASK", status = "OPEN", priority = "LOW" };
        var created = await owner.PostAsJsonAsync("/api/v1/issues", body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var url = created.Headers.Location!;
        await ReadDataAsync(await reader.GetAsync(url));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.PutAsJsonAsync(url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.DeleteAsync(url)).StatusCode);
        await ReadDataAsync(await owner.GetAsync(url));
    }
}
