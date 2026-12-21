using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class ChecklistTests(ApiFactory factory)
{
    [Fact]
    public async Task ItemsArePrivateAndCanBeManagedByDate()
    {
        using var person = factory.CreateClient();
        using var stranger = factory.CreateClient();
        const string path = "/api/v1/checklist";
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync(path)).StatusCode);
        await Login(person, "person@test.com");
        await Login(stranger, "stranger@test.com");
        var strangerId = (await ReadDataAsync(await stranger.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        await factory.GrantAdminAsync(strangerId);
        Assert.Equal(HttpStatusCode.BadRequest, (await person.PostAsJsonAsync(path,
            new { taskDate = "2028-02-29", title = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await person.PostAsJsonAsync(path,
            new { taskDate = "2028-02-30", title = "Invalid date" })).StatusCode);
        var created = await ReadDataAsync(await person.PostAsJsonAsync(path,
            new { taskDate = "2028-02-29", title = " Review " }));
        var url = path + "/" + created.GetProperty("id").GetGuid();
        Assert.Equal("Review", created.GetProperty("title").GetString());
        Assert.False(created.GetProperty("isCompleted").GetBoolean());
        Assert.Empty((await ReadDataAsync(await person.GetAsync(path + "?date=2028-03-01"))).EnumerateArray());
        const string query = path + "?date=2028-02-29";
        Assert.Empty((await ReadDataAsync(await stranger.GetAsync(query))).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(url, new { title = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PatchAsJsonAsync(url + "/complete", new { isCompleted = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync(url)).StatusCode);
        await ReadDataAsync(await person.PutAsJsonAsync(url, new { title = "Review notes" }));
        await ReadDataAsync(await person.PatchAsJsonAsync(url + "/complete", new { isCompleted = true }));
        var item = (await ReadDataAsync(await person.GetAsync(query)))[0];
        Assert.Equal("Review notes", item.GetProperty("title").GetString());
        Assert.True(item.GetProperty("isCompleted").GetBoolean());
        await ReadDataAsync(await person.PatchAsJsonAsync(url + "/complete", new { isCompleted = false }));
        Assert.False((await ReadDataAsync(await person.GetAsync(query)))[0].GetProperty("isCompleted").GetBoolean());
        await ReadDataAsync(await person.DeleteAsync(url));
        Assert.Empty((await ReadDataAsync(await person.GetAsync(query))).EnumerateArray());
    }
}
