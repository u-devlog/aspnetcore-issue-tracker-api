using System.Net;
using System.Net.Http.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class ReviewTests(ApiFactory factory)
{
    [Fact]
    public async Task AssigneeRequestsReviewAndRequesterRejectsOrApproves()
    {
        using var requester = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(requester, "requester@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        const string path = "/api/v1/issues";
        var assigneeId = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var body = new { title = "Review", type = "TASK", priority = "HIGH", status = "OPEN", assigneeId };
        Assert.Equal(HttpStatusCode.BadRequest, (await requester.PostAsJsonAsync(path, body with { status = "DONE" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await requester.PostAsJsonAsync(path, body with { status = "IN_REVIEW" })).StatusCode);
        var row = await ReadDataAsync(await requester.PostAsJsonAsync(path, body));
        var url = path + "/" + row.GetProperty("id").GetGuid();
        var status = url + "/status";
        Assert.Equal(HttpStatusCode.BadRequest, (await requester.PutAsJsonAsync(url, body with { status = "DONE" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.PatchAsJsonAsync(status, new { status = "IN_REVIEW" })).StatusCode);
        await ReadDataAsync(await worker.PatchAsJsonAsync(status, new { status = "IN_PROGRESS" }));
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.PatchAsJsonAsync(status, new { status = "DONE" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await requester.PatchAsJsonAsync(status, new { status = "IN_REVIEW" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await requester.PutAsJsonAsync(url, body with { status = "IN_REVIEW" })).StatusCode);
        await ReadDataAsync(await worker.PatchAsJsonAsync(status, new { status = "IN_REVIEW" }));
        var dashboard = await ReadDataAsync(await requester.GetAsync(path + "/dashboard"));
        Assert.Equal(1, dashboard.GetProperty("inReview").GetInt32());
        Assert.Equal(0, dashboard.GetProperty("done").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PatchAsJsonAsync(status, new { status = "DONE" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PatchAsJsonAsync(status, new { status = "DONE" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await requester.PatchAsJsonAsync(status, new { status = "IN_PROGRESS" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await requester.PutAsJsonAsync(url, body with { status = "IN_PROGRESS" })).StatusCode);
        await ReadDataAsync(await requester.PatchAsJsonAsync(status, new { status = "IN_PROGRESS", reason = "Please correct the result" }));
        var rejected = await ReadDataAsync(await worker.GetAsync(url));
        Assert.Equal("IN_PROGRESS", rejected.GetProperty("status").GetString());
        Assert.Equal("Please correct the result", rejected.GetProperty("reviewReason").GetString());
        var history = await ReadDataAsync(await requester.GetAsync(url + "/history"));
        var entry = history.GetProperty("items")[0];
        Assert.Equal("REJECT", entry.GetProperty("action").GetString());
        Assert.Equal("Please correct the result", entry.GetProperty("after").GetProperty("reviewReason").GetString());
        await ReadDataAsync(await worker.PatchAsJsonAsync(status, new { status = "IN_REVIEW" }));
        await ReadDataAsync(await requester.PatchAsJsonAsync(status, new { status = "DONE" }));
        var approved = await ReadDataAsync(await worker.GetAsync(url));
        Assert.Equal("DONE", approved.GetProperty("status").GetString());
        Assert.Null(approved.GetProperty("reviewReason").GetString());
        var notifications = await ReadDataAsync(await worker.GetAsync("/api/v1/notifications"));
        Assert.Contains(notifications.GetProperty("items").EnumerateArray(), item => item.GetProperty("kind").GetString() == "APPROVED");
        Assert.Contains(notifications.GetProperty("items").EnumerateArray(), item => item.GetProperty("kind").GetString() == "REJECTED");
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PatchAsJsonAsync(status, new { status = "OPEN" })).StatusCode);
        await ReadDataAsync(await requester.PatchAsJsonAsync(status, new { status = "OPEN" }));
        var otherId = (await ReadDataAsync(await other.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        await factory.GrantAdminAsync(otherId);
        await ReadDataAsync(await worker.PatchAsJsonAsync(status, new { status = "IN_PROGRESS" }));
        await ReadDataAsync(await other.PatchAsJsonAsync(status, new { status = "IN_REVIEW" }));
        await ReadDataAsync(await other.PatchAsJsonAsync(status, new { status = "DONE" }));
        Assert.Equal("DONE", (await ReadDataAsync(await worker.GetAsync(url))).GetProperty("status").GetString());
    }
}
