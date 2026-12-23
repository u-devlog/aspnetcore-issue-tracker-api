using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class DashboardTests(ApiFactory factory)
{
    [Fact]
    public async Task CountsAndDeadlinesRespectVisibilityAndDateBoundaries()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "owner@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        const string path = "/api/v1/issues";
        static async Task<JsonElement> Stats(HttpClient client) =>
            await ReadDataAsync(await client.GetAsync(path + "/dashboard?today=2028-02-29"));
        var assignee = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        async Task<JsonElement> Add(string? dueDate, string status = "OPEN", Guid? assigneeId = null) =>
            await ReadDataAsync(await owner.PostAsJsonAsync(path,
                new { title = "Task", type = "TASK", priority = "MEDIUM", status, dueDate, assigneeId }));
        await Add("2028-02-28", "IN_PROGRESS", assignee);
        await Add("2028-02-29");
        await Add("2028-03-03");
        await Add("2028-03-04");
        await Add(null);
        var completed = await Add("2028-02-27", "IN_PROGRESS");
        var statusUrl = path + "/" + completed.GetProperty("id").GetGuid() + "/status";
        await ReadDataAsync(await owner.PatchAsJsonAsync(statusUrl, new { status = "IN_REVIEW" }));
        await ReadDataAsync(await owner.PatchAsJsonAsync(statusUrl, new { status = "DONE" }));
        var deleted = await Add("2028-02-28");
        await ReadDataAsync(await owner.DeleteAsync(path + "/" + deleted.GetProperty("id").GetGuid()));
        var stats = await Stats(owner);
        Assert.Equal(6, stats.GetProperty("total").GetInt32());
        Assert.Equal(4, stats.GetProperty("open").GetInt32());
        Assert.Equal(1, stats.GetProperty("inProgress").GetInt32());
        Assert.Equal(1, stats.GetProperty("done").GetInt32());
        Assert.Equal(16.7m, stats.GetProperty("completionRate").GetDecimal());
        Assert.Equal(2, stats.GetProperty("upcoming").GetProperty("total").GetInt32());
        Assert.Equal(1, stats.GetProperty("overdue").GetProperty("total").GetInt32());
        Assert.Equal(1, (await Stats(worker)).GetProperty("total").GetInt32());
        var empty = await Stats(other);
        Assert.Equal(0, empty.GetProperty("total").GetInt32());
        Assert.Equal(0m, empty.GetProperty("completionRate").GetDecimal());
        Assert.Equal(0, empty.GetProperty("overdue").GetProperty("items").GetArrayLength());
    }
}
