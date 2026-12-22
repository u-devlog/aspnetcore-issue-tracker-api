using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Starter.Api.Services;

[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Path = "/api/v1/hubs/notifications";
}

public sealed class NotificationUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        Guid.TryParse(connection.User?.FindFirst("sub")?.Value, out var id) ? id.ToString() : null;
}
