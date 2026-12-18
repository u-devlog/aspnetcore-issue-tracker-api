using System.Net.Http.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class IssueCacheTests(ApiFactory factory)
{
    [Fact]
    public async Task RepeatedListsRespectViewerFiltersAndReassignment()
    {
        using var owner = factory.CreateClient();
        using var reader = factory.CreateClient();
        await Login(owner, "owner@example.com");
        await Login(reader, "reader@example.com");
        var profile = await ReadDataAsync(await reader.GetAsync("/api/v1/users/me"));
        var id = profile.GetProperty("id").GetGuid();
        const string path = "/api/v1/issues";

        static async Task<string[]> Titles(HttpClient client, string suffix = "")
        {
            var page = await ReadDataAsync(await client.GetAsync("/api/v1/issues" + suffix));
            return page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!).ToArray();
        }

        Assert.Empty(await Titles(owner));
        var body = new { title = "First", status = "OPEN", priority = "HIGH", type = "TASK", assigneeId = (Guid?)id };
        var row = await ReadDataAsync(await owner.PostAsJsonAsync(path, body));
        var url = path + "/" + row.GetProperty("id").GetGuid();
        Assert.Equal("First", Assert.Single(await Titles(owner)));
        Assert.Equal("First", Assert.Single(await Titles(reader)));
        Assert.Equal("First", Assert.Single(await Titles(reader)));
        Assert.Empty(await Titles(reader, "?status=DONE"));
        Assert.Empty(await Titles(owner, "?assignedToMe=true"));
        await ReadDataAsync(await owner.PutAsJsonAsync(url, body with { title = "Second", assigneeId = null }));
        Assert.Empty(await Titles(reader));
        Assert.Equal("Second", Assert.Single(await Titles(owner)));
        await ReadDataAsync(await owner.DeleteAsync(url));
        Assert.Empty(await Titles(owner));
        await ReadDataAsync(await owner.PostAsync(url + "/restore", null));
        Assert.Equal("Second", Assert.Single(await Titles(owner)));
    }
}
