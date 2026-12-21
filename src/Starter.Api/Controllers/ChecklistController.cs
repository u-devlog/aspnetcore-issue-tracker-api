using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Services;

namespace Starter.Api.Controllers;

[Route("api/v1/checklist")]
public sealed class ChecklistController(ChecklistService service) : AuthenticatedController
{
    [HttpGet]
    public async Task<ApiResponse<List<ChecklistItemResponse>>> List(DateOnly? date = null) =>
        new(await service.ListAsync(UserId, date ?? DateOnly.FromDateTime(DateTime.UtcNow)));

    [HttpPost]
    public async Task<ApiResponse<ChecklistItemResponse>> Create(CreateChecklistItemRequest request) =>
        new(await service.CreateAsync(UserId, request));

    [HttpPut("{id:guid}")]
    public async Task<ApiResponse<bool>> Rename(Guid id, RenameChecklistItemRequest request)
    {
        await service.RenameAsync(UserId, id, request);
        return new(true);
    }

    [HttpPatch("{id:guid}/complete")]
    public async Task<ApiResponse<bool>> Complete(Guid id, CompleteChecklistItemRequest request)
    {
        await service.CompleteAsync(UserId, id, request);
        return new(true);
    }

    [HttpDelete("{id:guid}")]
    public async Task<ApiResponse<bool>> Delete(Guid id)
    {
        await service.DeleteAsync(UserId, id);
        return new(true);
    }
}
