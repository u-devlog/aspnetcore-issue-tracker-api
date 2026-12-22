using Microsoft.AspNetCore.SignalR;

namespace Starter.Api.Services;

public sealed class NotificationPublisher(IHubContext<NotificationHub> hub, ILogger<NotificationPublisher> logger)
{
    public async Task PublishAsync(IEnumerable<Guid> recipients)
    {
        var users = recipients.Distinct().Select(id => id.ToString()).ToArray();
        if (users.Length == 0) return;

        try
        {
            await hub.Clients.Users(users).SendAsync("NotificationsChanged");
        }
        catch (Exception ex)
        {
            // The database transaction is already committed. Polling can recover missed events.
            logger.LogWarning(ex, "Failed to dispatch notification invalidation.");
        }
    }
}
