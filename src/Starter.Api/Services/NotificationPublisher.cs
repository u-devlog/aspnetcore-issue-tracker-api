using Microsoft.AspNetCore.SignalR;

namespace Starter.Api.Services;

public sealed class NotificationPublisher(IHubContext<NotificationHub> hub, ILogger<NotificationPublisher> logger)
{
    public Task PublishAsync(IEnumerable<Guid> recipients) => PublishAsync(recipients, "NotificationsChanged");

    public Task PublishIssuesChangedAsync(IEnumerable<Guid> recipients) => PublishAsync(recipients, "IssuesChanged");

    private async Task PublishAsync(IEnumerable<Guid> recipients, string eventName)
    {
        var users = recipients.Distinct().Select(id => id.ToString()).ToArray();
        if (users.Length == 0) return;

        try
        {
            await hub.Clients.Users(users).SendAsync(eventName);
        }
        catch (Exception ex)
        {
            // The database transaction is already committed. Polling can recover missed events.
            logger.LogWarning(ex, "Failed to dispatch realtime invalidation.");
        }
    }
}
