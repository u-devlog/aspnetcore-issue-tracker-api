using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[Route("api/v1/recurring-tasks")]
public sealed class RecurringTasksController(IIssueService service) : AuthenticatedController
{
    [HttpGet]
    public async Task<ApiResponse<List<RecurringTaskResponse>>> List() =>
        new(await service.RecurringTasksAsync(UserId));

    [HttpPost]
    public async Task<ApiResponse<Guid>> Create(RecurringTaskRequest request) =>
        new(await service.CreateRecurringTaskAsync(UserId, request));

    [HttpPut("{id:guid}")]
    public async Task<ApiResponse<bool>> Update(Guid id, RecurringTaskRequest request)
    {
        await service.UpdateRecurringTaskAsync(UserId, id, request);
        return new(true);
    }

    [HttpPatch("{id:guid}/active")]
    public async Task<ApiResponse<bool>> Activate(Guid id, RecurringTaskActivation request)
    {
        await service.ActivateRecurringTaskAsync(UserId, id, request);
        return new(true);
    }
}
