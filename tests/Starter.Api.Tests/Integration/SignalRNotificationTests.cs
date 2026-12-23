using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class SignalRNotificationTests(ApiFactory factory)
{
    [Fact]
    public async Task SavedNotificationsReachOnlyRecipientConnections()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        const string hubPath = "/api/v1/hubs/notifications";
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostAsync(hubPath + "/negotiate", null)).StatusCode);
        await Login(owner, "owner@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        var id = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();

        await using var ownerHub = factory.CreateNotificationConnection(owner);
        await using var workerHub = factory.CreateNotificationConnection(worker);
        await using var otherHub = factory.CreateNotificationConnection(other);
        var ownerEvents = Channel.CreateUnbounded<bool>();
        var workerEvents = Channel.CreateUnbounded<bool>();
        var otherEvents = Channel.CreateUnbounded<bool>();
        using var ownerSub = ownerHub.On("NotificationsChanged", () => ownerEvents.Writer.TryWrite(true));
        using var workerSub = workerHub.On("NotificationsChanged", () => workerEvents.Writer.TryWrite(true));
        using var otherSub = otherHub.On("NotificationsChanged", () => otherEvents.Writer.TryWrite(true));
        await Task.WhenAll(ownerHub.StartAsync(), workerHub.StartAsync(), otherHub.StartAsync());

        static async Task WaitForEvent(Channel<bool> events)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            await events.Reader.ReadAsync(timeout.Token);
        }

        var issue = await ReadDataAsync(await owner.PostAsJsonAsync("/api/v1/issues",
            new { title = "Realtime", type = "TASK", priority = "HIGH", status = "OPEN", assigneeId = id }));
        await WaitForEvent(workerEvents);
        var inbox = await ReadDataAsync(await worker.GetAsync("/api/v1/notifications"));
        Assert.Equal(1, inbox.GetProperty("unreadCount").GetInt32());

        var notificationId = inbox.GetProperty("items")[0].GetProperty("id").GetGuid();
        await ReadDataAsync(await worker.PatchAsync("/api/v1/notifications/" + notificationId + "/read", null));
        await WaitForEvent(workerEvents);
        Assert.Equal(0, (await ReadDataAsync(await worker.GetAsync("/api/v1/notifications"))).GetProperty("unreadCount").GetInt32());
        Assert.False(ownerEvents.Reader.TryRead(out _));

        var path = "/api/v1/issues/" + issue.GetProperty("id").GetGuid();
        await ReadDataAsync(await worker.PatchAsJsonAsync(path + "/status", new { status = "IN_PROGRESS" }));
        await WaitForEvent(ownerEvents);
        await ReadDataAsync(await worker.PostAsJsonAsync(path + "/comments", new { body = "Done" }));
        await WaitForEvent(ownerEvents);
        var ownerInbox = await ReadDataAsync(await owner.GetAsync("/api/v1/notifications"));
        Assert.Equal(2, ownerInbox.GetProperty("unreadCount").GetInt32());
        Assert.False(workerEvents.Reader.TryRead(out _));
        Assert.False(otherEvents.Reader.TryRead(out _));
    }
}
