using System.Net;
using System.Net.Http.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class CommentApiTests(ApiFactory factory)
{
    [Fact]
    public async Task AssigneeCanChangeStatusAndManageOwnCommentsOnly()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "owner@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        static async Task<Guid> Me(HttpClient client) =>
            (await ReadDataAsync(await client.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var issue = new { title = "Task", type = "TASK", priority = "HIGH", status = "OPEN", assigneeId = await Me(worker) };
        var created = await ReadDataAsync(await owner.PostAsJsonAsync("/api/v1/issues", issue));
        var path = "/api/v1/issues/" + created.GetProperty("id").GetGuid();
        var comments = path + "/comments";
        var status = new { status = "IN_PROGRESS" };
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PutAsJsonAsync(path, issue)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PatchAsJsonAsync(path + "/status", status)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.PatchAsJsonAsync(path + "/status", issue)).StatusCode);
        await ReadDataAsync(await worker.PatchAsJsonAsync(path + "/status", status));
        Assert.Equal("IN_PROGRESS", (await ReadDataAsync(await owner.GetAsync(path))).GetProperty("status").GetString());
        var input = new { body = "Working" };
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(comments)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(comments, input)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.PostAsJsonAsync(comments, new { body = " " })).StatusCode);
        await ReadDataAsync(await worker.PostAsJsonAsync(comments, input));
        var list = await ReadDataAsync(await owner.GetAsync(comments));
        var item = comments + "/" + list.GetProperty("items")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync(item)).StatusCode);
        await ReadDataAsync(await worker.PutAsJsonAsync(item, new { body = "Done" }));
        await factory.GrantAdminAsync(await Me(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(item, input)).StatusCode);
        await ReadDataAsync(await other.DeleteAsync(item));
        await ReadDataAsync(await owner.DeleteAsync(path));
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PostAsJsonAsync(comments, input)).StatusCode);
    }
}
