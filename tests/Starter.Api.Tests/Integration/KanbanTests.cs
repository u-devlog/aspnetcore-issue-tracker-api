using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class KanbanTests(ApiFactory factory)
{
    [Fact]
    public async Task MovingBetweenColumnsRespectsAccessHistoryAndNotifications()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "requester@test.com");
        await Login(worker, "assignee@test.com");
        await Login(other, "other@test.com");
        static async Task<Guid> Me(HttpClient client) =>
            (await ReadDataAsync(await client.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        const string path = "/api/v1/issues";
        static async Task<JsonElement> Column(HttpClient client, string status) =>
            (await ReadDataAsync(await client.GetAsync(path + "?sortBy=updatedAt&sortOrder=desc&status=" + status)))
                .GetProperty("items");
        var created = await ReadDataAsync(await owner.PostAsJsonAsync(path,
            new { title = "Move", status = "OPEN", priority = "HIGH", type = "TASK", assigneeId = await Me(worker) }));
        var id = created.GetProperty("id").GetGuid();
        var url = path + "/" + id;
        var change = url + "/status";
        var progress = new { status = "IN_PROGRESS" };
        Assert.Empty((await Column(other, "OPEN")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await other.PatchAsJsonAsync(change, progress)).StatusCode);
        Assert.Equal(id, (await Column(worker, "OPEN"))[0].GetProperty("id").GetGuid());
        await ReadDataAsync(await worker.PatchAsJsonAsync(change, progress));
        await ReadDataAsync(await worker.PatchAsJsonAsync(change, progress));
        Assert.Empty((await Column(worker, "OPEN")).EnumerateArray());
        Assert.Equal(id, (await Column(owner, "IN_PROGRESS"))[0].GetProperty("id").GetGuid());
        var history = await ReadDataAsync(await owner.GetAsync(url + "/history"));
        Assert.Equal(2, history.GetProperty("total").GetInt32());
        Assert.Equal("IN_PROGRESS", history.GetProperty("items")[0].GetProperty("after").GetProperty("status").GetString());
        var alerts = await ReadDataAsync(await owner.GetAsync("/api/v1/notifications"));
        Assert.Equal(1, alerts.GetProperty("unreadCount").GetInt32());
        Assert.Equal("STATUS", alerts.GetProperty("items")[0].GetProperty("kind").GetString());
        await ReadDataAsync(await worker.PatchAsJsonAsync(change, new { status = "IN_REVIEW" }));
        await ReadDataAsync(await owner.PatchAsJsonAsync(change, new { status = "DONE" }));
        Assert.Equal(id, (await Column(worker, "DONE"))[0].GetProperty("id").GetGuid());
        await factory.GrantAdminAsync(await Me(other));
        await ReadDataAsync(await other.PatchAsJsonAsync(change, new { status = "OPEN" }));
        Assert.Equal(id, (await Column(owner, "OPEN"))[0].GetProperty("id").GetGuid());
    }
}
