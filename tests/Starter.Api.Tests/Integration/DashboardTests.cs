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
    public async Task TodayTasksIncludeOnlyOwnActiveAssignmentsDueTodayOrEarlier()
    {
        using var requester = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(requester, "requester@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        const string path = "/api/v1/issues";
        const string dashboard = path + "/dashboard?today=2028-02-29";
        var workerId = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var otherId = (await ReadDataAsync(await other.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        async Task<JsonElement> Add(string? date, Guid? assignee, string status = "OPEN") =>
            await ReadDataAsync(await requester.PostAsJsonAsync(path,
                new { title = "Today task", type = "TASK", priority = "HIGH", status, dueDate = date, assigneeId = assignee }));

        var dueToday = await Add("2028-02-29", workerId);
        var overdue = await Add("2028-02-28", workerId, "IN_PROGRESS");
        await Add("2028-03-01", workerId);
        await Add(null, workerId);
        await Add("2028-02-27", workerId, "DONE");
        await Add("2028-02-29", otherId);
        await Add("2028-02-29", null);
        var deleted = await Add("2028-02-29", workerId);
        await ReadDataAsync(await requester.DeleteAsync(path + "/" + deleted.GetProperty("id").GetGuid()));

        static void Check(JsonElement stats, string key, JsonElement expected)
        {
            var page = stats.GetProperty(key);
            Assert.Equal(1, page.GetProperty("total").GetInt32());
            Assert.Equal(expected.GetProperty("id").GetGuid(), page.GetProperty("items")[0].GetProperty("id").GetGuid());
        }

        var stats = await ReadDataAsync(await worker.GetAsync(dashboard));
        Check(stats, "myToday", dueToday);
        Check(stats, "myOverdue", overdue);
        var requesterStats = await ReadDataAsync(await requester.GetAsync(dashboard));
        Assert.Equal(0, requesterStats.GetProperty("myToday").GetProperty("total").GetInt32());
        await factory.GrantAdminAsync(otherId);
        var adminStats = await ReadDataAsync(await other.GetAsync(dashboard));
        Assert.Equal(1, adminStats.GetProperty("myToday").GetProperty("total").GetInt32());
        Assert.Equal(0, adminStats.GetProperty("myOverdue").GetProperty("total").GetInt32());

        await ReadDataAsync(await worker.PatchAsJsonAsync(path + "/" + dueToday.GetProperty("id").GetGuid() + "/status",
            new { status = "DONE" }));
        stats = await ReadDataAsync(await worker.GetAsync(dashboard));
        Assert.Equal(0, stats.GetProperty("myToday").GetProperty("total").GetInt32());
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await worker.GetAsync(dashboard + "&todayPage=0")).StatusCode);
    }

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
        await Add("2028-02-27", "DONE");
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
