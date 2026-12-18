using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[Route("api/v1/notifications")]
public sealed class NotificationsController(IIssueService service) : AuthenticatedController
{
    [HttpGet]
    public async Task<ApiResponse<NotificationPage>> List(int page = 1) =>
        new(await service.NotificationsAsync(UserId, page));

    [HttpPatch("{id:guid}/read")]
    public async Task<ApiResponse<bool>> Read(Guid id)
    {
        await service.ReadNotificationAsync(UserId, id);
        return new(true);
    }
}
