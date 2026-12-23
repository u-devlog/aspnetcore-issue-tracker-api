using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class NotificationApiTests(ApiFactory factory)
{
    private const string Inbox = "/api/v1/notifications";
    private static async Task<JsonElement> List(HttpClient client) =>
        await ReadDataAsync(await client.GetAsync(Inbox));

    [Fact]
    public async Task NotificationsArePrivateAndFollowIssueAccess()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        await Login(owner, "owner@test.com");
        await Login(worker, "worker@test.com");
        var me = await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"));
        var issue = new { title = "Work", type = "TASK", priority = "HIGH", status = "OPEN", assigneeId = me.GetProperty("id").GetGuid() };
        var created = await ReadDataAsync(await owner.PostAsJsonAsync("/api/v1/issues", issue));
        var path = "/api/v1/issues/" + created.GetProperty("id").GetGuid();
        await ReadDataAsync(await owner.PutAsJsonAsync(path, issue));
        var list = await List(worker);
        Assert.Equal(1, list.GetProperty("unreadCount").GetInt32());
        var item = list.GetProperty("items")[0];
        Assert.Equal("ASSIGNED", item.GetProperty("kind").GetString());
        var read = Inbox + "/" + item.GetProperty("id").GetGuid() + "/read";
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PatchAsync(read, null)).StatusCode);
        await ReadDataAsync(await worker.PatchAsync(read, null));
        await ReadDataAsync(await worker.PatchAsJsonAsync(path + "/status", new { status = "IN_PROGRESS" }));
        Assert.Equal("STATUS", (await List(owner)).GetProperty("items")[0].GetProperty("kind").GetString());
        await ReadDataAsync(await worker.PostAsJsonAsync(path + "/comments", new { body = "Done" }));
        var updates = await List(owner);
        Assert.Equal(2, updates.GetProperty("unreadCount").GetInt32());
        Assert.Equal("COMMENT", updates.GetProperty("items")[0].GetProperty("kind").GetString());
        Assert.Equal(0, (await List(worker)).GetProperty("unreadCount").GetInt32());
        await ReadDataAsync(await owner.PutAsJsonAsync(path, new { issue.title, issue.type, issue.priority, status = "IN_PROGRESS" }));
        Assert.Equal(0, (await List(worker)).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PatchAsync(read, null)).StatusCode);
    }
}
