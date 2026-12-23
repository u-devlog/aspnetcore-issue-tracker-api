using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Starter.Api.Enums;
using Starter.Api.Services;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class RecurringTaskTests(ApiFactory factory)
{
    [Fact]
    public async Task GenerationIsPrivateResumableAndIdempotent()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "owner@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        var workerId = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var project = (await ReadDataAsync(await owner.PostAsJsonAsync("/api/v1/projects", new { name = "Recurring" }))).GetGuid();
        const string path = "/api/v1/recurring-tasks";
        var year = DateTime.UtcNow.Year + 1;
        var january = new DateOnly(year, 1, 31);
        var february = new DateOnly(year, 2, DateTime.DaysInMonth(year, 2));
        var march = new DateOnly(year, 3, 31);
        var body = new { title = "Monthly report", type = "TASK", priority = "HIGH", assigneeId = workerId,
            projectId = project, frequency = "MONTHLY", startDate = january };
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(path, body with { title = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync(path, body)).StatusCode);
        var id = (await ReadDataAsync(await owner.PostAsJsonAsync(path, body))).GetGuid();
        var url = path + "/" + id;
        Assert.Empty((await ReadDataAsync(await worker.GetAsync(path))).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PutAsJsonAsync(url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PatchAsJsonAsync(url + "/active", new { active = false })).StatusCode);

        await using var ownerHub = factory.CreateNotificationConnection(owner);
        await using var workerHub = factory.CreateNotificationConnection(worker);
        await using var otherHub = factory.CreateNotificationConnection(other);
        var ownerEvent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var workerEvent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var otherEvent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var ownerSub = ownerHub.On("IssuesChanged", () => ownerEvent.TrySetResult(true));
        using var workerSub = workerHub.On("IssuesChanged", () => workerEvent.TrySetResult(true));
        using var otherSub = otherHub.On("IssuesChanged", () => otherEvent.TrySetResult(true));
        await Task.WhenAll(ownerHub.StartAsync(), workerHub.StartAsync(), otherHub.StartAsync());
        var counts = await Task.WhenAll(factory.GenerateRecurringAsync(february),
            factory.GenerateRecurringAsync(february));
        Assert.Equal(2, counts.Sum());
        await Task.WhenAll(ownerEvent.Task, workerEvent.Task).WaitAsync(TimeSpan.FromSeconds(8));
        Assert.False(otherEvent.Task.IsCompleted);
        Assert.Equal(0, await factory.GenerateRecurringAsync(february));
        var tasks = await ReadDataAsync(await owner.GetAsync(path));
        Assert.Equal(march.ToString("yyyy-MM-dd"), tasks[0].GetProperty("nextDate").GetString());
        const string issues = "/api/v1/issues";
        var rows = await ReadDataAsync(await worker.GetAsync(issues + "?sortBy=dueDate&sortOrder=asc"));
        Assert.Equal(2, rows.GetProperty("total").GetInt32());
        Assert.Equal(january.ToString("yyyy-MM-dd"), rows.GetProperty("items")[0].GetProperty("dueDate").GetString());
        Assert.Equal(february.ToString("yyyy-MM-dd"), rows.GetProperty("items")[1].GetProperty("dueDate").GetString());
        Assert.Equal(id, rows.GetProperty("items")[0].GetProperty("recurringTaskId").GetGuid());
        Assert.Equal(2, (await ReadDataAsync(await worker.GetAsync("/api/v1/notifications"))).GetProperty("unreadCount").GetInt32());

        await ReadDataAsync(await owner.PatchAsJsonAsync(url + "/active", new { active = false }));
        Assert.Equal(0, await factory.GenerateRecurringAsync(march));
        await ReadDataAsync(await owner.PatchAsJsonAsync("/api/v1/projects/" + project + "/archive", new { archived = true }));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PatchAsJsonAsync(url + "/active", new { active = true })).StatusCode);
        await ReadDataAsync(await owner.PatchAsJsonAsync("/api/v1/projects/" + project + "/archive", new { archived = false }));
        await ReadDataAsync(await owner.PatchAsJsonAsync(url + "/active", new { active = true }));
        Assert.Equal(1, await factory.GenerateRecurringAsync(march));
        Assert.Equal(3, (await ReadDataAsync(await worker.GetAsync(issues))).GetProperty("total").GetInt32());
    }

    [Fact]
    public void DatesFollowTheOriginalAnchor()
    {
        var anchor = new DateOnly(2028, 1, 31);
        Assert.Equal(new DateOnly(2028, 2, 29), RecurringSchedule.After(anchor, RecurrenceFrequency.MONTHLY, anchor));
        Assert.Equal(new DateOnly(2028, 3, 31), RecurringSchedule.After(anchor, RecurrenceFrequency.MONTHLY, new DateOnly(2028, 2, 29)));
        Assert.Equal(new DateOnly(2028, 2, 7), RecurringSchedule.After(anchor, RecurrenceFrequency.WEEKLY, anchor));
        Assert.Equal(new DateOnly(2028, 2, 1), RecurringSchedule.After(anchor, RecurrenceFrequency.DAILY, anchor));
        Assert.Equal(new DateOnly(2028, 2, 14), RecurringSchedule.FirstOnOrAfter(anchor, RecurrenceFrequency.WEEKLY, new DateOnly(2028, 2, 8)));
    }
}
