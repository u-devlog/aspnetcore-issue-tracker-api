using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class CalendarTests(ApiFactory factory)
{
    [Fact]
    public async Task CalendarIncludesDateBoundariesAndOnlyVisibleActiveIssues()
    {
        using var requester = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(requester, "requester@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        const string path = "/api/v1/issues";
        const string range = path + "/calendar?from=2028-02-01&to=2028-02-29";
        var workerId = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        async Task<JsonElement> Add(string? date, Guid? assignee = null) =>
            await ReadDataAsync(await requester.PostAsJsonAsync(path,
                new { title = "Calendar", type = "TASK", priority = "LOW", status = "OPEN", dueDate = date, assigneeId = assignee }));
        await Add("2028-01-31");
        var first = await Add("2028-02-01", workerId);
        var last = await Add("2028-02-29");
        await Add("2028-03-01");
        await Add(null);
        var deleted = await Add("2028-02-15", workerId);
        await ReadDataAsync(await requester.DeleteAsync(path + "/" + deleted.GetProperty("id").GetGuid()));
        var ownerCalendar = await ReadDataAsync(await requester.GetAsync(range));
        Assert.Equal(2, ownerCalendar.GetProperty("total").GetInt32());
        Assert.Equal(first.GetProperty("id").GetGuid(), ownerCalendar.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(last.GetProperty("id").GetGuid(), ownerCalendar.GetProperty("items")[1].GetProperty("id").GetGuid());
        var workerCalendar = await ReadDataAsync(await worker.GetAsync(range));
        Assert.Equal(1, workerCalendar.GetProperty("total").GetInt32());
        Assert.Equal(first.GetProperty("id").GetGuid(), workerCalendar.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(0, (await ReadDataAsync(await other.GetAsync(range))).GetProperty("total").GetInt32());
        var adminId = (await ReadDataAsync(await other.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        await factory.GrantAdminAsync(adminId);
        Assert.Contains((await ReadDataAsync(await other.GetAsync(range))).GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == last.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.GetAsync(path + "/calendar?from=2028-03-01&to=2028-02-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.GetAsync(path + "/calendar?from=2028-01-01&to=2028-04-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.GetAsync(range + "&page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.GetAsync(path + "/calendar")).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(range)).StatusCode);
    }
}
