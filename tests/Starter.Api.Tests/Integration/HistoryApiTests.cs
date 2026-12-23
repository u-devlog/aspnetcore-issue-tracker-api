using System.Net;
using System.Net.Http.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class HistoryApiTests(ApiFactory factory)
{
    [Fact]
    public async Task HistoryTracksChangesAndRestrictsDeletedIssues()
    {
        using var owner = factory.CreateClient();
        using var reader = factory.CreateClient();
        using var admin = factory.CreateClient();
        await Login(owner, "owner@example.com");
        await Login(reader, "reader@example.com");
        await Login(admin, "admin@example.com");
        const string me = "/api/v1/users/me";
        var readerId = (await ReadDataAsync(await reader.GetAsync(me))).GetProperty("id").GetGuid();
        var adminId = (await ReadDataAsync(await admin.GetAsync(me))).GetProperty("id").GetGuid();
        await factory.GrantAdminAsync(adminId);

        const string path = "/api/v1/issues";
        var body = new { title = "Review", status = "OPEN", priority = "LOW", type = "TASK", assigneeId = readerId };
        var issue = await ReadDataAsync(await owner.PostAsJsonAsync(path, body));
        var url = path + "/" + issue.GetProperty("id").GetString();
        var history = url + "/history";
        var restore = url + "/restore";
        await ReadDataAsync(await owner.PutAsJsonAsync(url, body with { status = "IN_PROGRESS" }));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync(history)).StatusCode);
        await ReadDataAsync(await owner.DeleteAsync(url));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(url)).StatusCode);
        Assert.Equal(0, (await ReadDataAsync(await owner.GetAsync(path))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync(url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.PostAsync(restore, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync(history)).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(history)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(history + "?pageSize=0")).StatusCode);
        const string trash = path + "?deletedOnly=true";
        var deleted = await ReadDataAsync(await owner.GetAsync(trash));
        Assert.Equal(issue.GetProperty("id").GetGuid(), deleted.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(0, (await ReadDataAsync(await reader.GetAsync(trash))).GetProperty("total").GetInt32());
        var all = await ReadDataAsync(await admin.GetAsync(trash));
        Assert.Contains(all.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == issue.GetProperty("id").GetGuid());
        await ReadDataAsync(await admin.GetAsync(history));
        var restored = await ReadDataAsync(await admin.PostAsync(restore, null));
        Assert.Equal(0, (await ReadDataAsync(await owner.GetAsync(trash))).GetProperty("total").GetInt32());
        Assert.Equal("IN_PROGRESS", restored.GetProperty("status").GetString());
        await ReadDataAsync(await reader.GetAsync(url));

        var first = await ReadDataAsync(await owner.GetAsync(history + "?pageSize=2"));
        Assert.Equal(4, first.GetProperty("total").GetInt32());
        var items = first.GetProperty("items");
        Assert.Equal("RESTORE", items[0].GetProperty("action").GetString());
        Assert.Equal(adminId, items[0].GetProperty("changedBy").GetGuid());
        Assert.Equal(DateTimeKind.Utc, items[0].GetProperty("changedAt").GetDateTime().Kind);
        Assert.Null(items[0].GetProperty("after").GetProperty("deletedAt").GetString());
        Assert.Equal("DELETE", items[1].GetProperty("action").GetString());
        Assert.NotNull(items[1].GetProperty("after").GetProperty("deletedAt").GetString());

        var second = await ReadDataAsync(await owner.GetAsync(history + "?page=2&pageSize=2"));
        items = second.GetProperty("items");
        Assert.Equal("UPDATE", items[0].GetProperty("action").GetString());
        Assert.Equal("OPEN", items[0].GetProperty("before").GetProperty("status").GetString());
        Assert.Equal("IN_PROGRESS", items[0].GetProperty("after").GetProperty("status").GetString());
        Assert.Equal("CREATE", items[1].GetProperty("action").GetString());
        await ReadDataAsync(await owner.DeleteAsync(url));
        await ReadDataAsync(await owner.PostAsync(restore, null));
    }
}
