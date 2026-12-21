using System.Net;
using System.Net.Http.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class DueDateTests(ApiFactory factory)
{
    [Fact]
    public async Task DueDatesSortWithMissingLastAndCanBeCleared()
    {
        using var client = factory.CreateClient();
        await Login(client, "dates@test.com");
        const string path = "/api/v1/issues";
        static object Issue(string? dueDate) =>
            new { title = "Task", type = "TASK", priority = "HIGH", status = "OPEN", dueDate };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(path, Issue("2027-02-29"))).StatusCode);
        await ReadDataAsync(await client.PostAsJsonAsync(path, Issue(null)));
        await ReadDataAsync(await client.PostAsJsonAsync(path, Issue("2028-03-01")));
        var row = await ReadDataAsync(await client.PostAsJsonAsync(path, Issue("2028-02-29")));
        var url = path + "/" + row.GetProperty("id").GetGuid();
        foreach (var order in new[] { "asc", "desc" })
        {
            var list = await ReadDataAsync(await client.GetAsync(path + "?sortBy=dueDate&sortOrder=" + order));
            var items = list.GetProperty("items");
            Assert.Equal(order == "asc" ? "2028-02-29" : "2028-03-01", items[0].GetProperty("dueDate").GetString());
            Assert.Null(items[2].GetProperty("dueDate").GetString());
        }
        await ReadDataAsync(await client.PutAsJsonAsync(url, Issue(null)));
        Assert.Null((await ReadDataAsync(await client.GetAsync(url))).GetProperty("dueDate").GetString());
        var history = await ReadDataAsync(await client.GetAsync(url + "/history"));
        var change = history.GetProperty("items")[0];
        Assert.Equal("2028-02-29", change.GetProperty("before").GetProperty("dueDate").GetString());
        Assert.Null(change.GetProperty("after").GetProperty("dueDate").GetString());
    }
}
