using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[Route("api/v1/issues")]
public sealed class IssuesController(IIssueService service) : AuthenticatedController
{
    [HttpGet]
    public async Task<ApiResponse<PagedResponse<IssueResponse>>> List([FromQuery] IssueQueryRequest query) =>
        new(await service.ListAsync(UserId, query));

    [HttpGet("{id:guid}")]
    public async Task<ApiResponse<IssueResponse>> Get(Guid id) =>
        new(await service.GetAsync(UserId, id));

    [HttpPost]
    [ProducesResponseType<ApiResponse<IssueResponse>>(201)]
    public async Task<IActionResult> Create(CreateIssueRequest request)
    {
        var row = await service.CreateAsync(UserId, request);
        return CreatedAtAction(nameof(Get), new { id = row.Id },
            new ApiResponse<IssueResponse>(row));
    }

    [HttpPut("{id:guid}")]
    public async Task<ApiResponse<IssueResponse>> Update(Guid id, UpdateIssueRequest request) =>
        new(await service.UpdateAsync(UserId, id, request));

    [HttpGet("{id:guid}/history")]
    public async Task<ApiResponse<PagedResponse<Entities.IssueHistory>>> History(
        Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        new(await service.HistoryAsync(UserId, id, page, pageSize));

    [HttpPost("{id:guid}/restore")]
    public async Task<ApiResponse<IssueResponse>> Restore(Guid id) =>
        new(await service.RestoreAsync(UserId, id));

    [HttpDelete("{id:guid}")]
    public async Task<ApiResponse<bool>> Delete(Guid id)
    {
        await service.DeleteAsync(UserId, id);
        return new(true);
    }
}
