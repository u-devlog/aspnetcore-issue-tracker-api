using System.Net;
using System.Net.Http.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class AssigneeTests(ApiFactory factory)
{
    [Fact]
    public async Task SearchAndFilterRespectViewer()
    {
        using var author = factory.CreateClient();
        using var reader = factory.CreateClient();
        const string search = "/api/v1/users/assignees/search";
        Assert.Equal(HttpStatusCode.Unauthorized, (await author.PostAsJsonAsync(search, new { keyword = "test" })).StatusCode);
        await Login(author, "author@example.com");
        await Login(reader, "reader@example.com");
        var me = await ReadDataAsync(await reader.GetAsync("/api/v1/users/me"));
        var email = me.GetProperty("email").GetString();
        var result = await ReadDataAsync(await author.PostAsJsonAsync(search, new { keyword = email }));
        Assert.Single(result.EnumerateArray());
        Assert.Contains("***", result[0].GetProperty("email").GetString());
        Assert.Equal(3, result[0].EnumerateObject().Count());
        var body = new { title = "Example", status = "OPEN", type = "TASK", priority = "HIGH", assigneeId = me.GetProperty("id").GetGuid() };
        var issue = await ReadDataAsync(await author.PostAsJsonAsync("/api/v1/issues", body));
        Assert.Equal("Tester", issue.GetProperty("assignee").GetProperty("name").GetString());
        const string mine = "/api/v1/issues?assignedToMe=true";
        Assert.Equal(0, (await ReadDataAsync(await author.GetAsync(mine))).GetProperty("total").GetInt32());
        var page = await ReadDataAsync(await reader.GetAsync(mine));
        Assert.Equal(email, page.GetProperty("items")[0].GetProperty("assignee").GetProperty("email").GetString());
    }
}
