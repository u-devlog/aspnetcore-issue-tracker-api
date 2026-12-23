using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[Route("api/v1/projects")]
public sealed class ProjectsController(IIssueService service) : AuthenticatedController
{
    [HttpGet]
    public async Task<ApiResponse<List<ProjectResponse>>> List() =>
        new(await service.ProjectsAsync(UserId));

    [HttpPost]
    public async Task<ApiResponse<Guid>> Create(ProjectRequest request) =>
        new(await service.CreateProjectAsync(UserId, request));

    [HttpPut("{id:guid}")]
    public async Task<ApiResponse<bool>> Update(Guid id, ProjectRequest request)
    {
        await service.UpdateProjectAsync(UserId, id, request);
        return new(true);
    }

    [HttpPatch("{id:guid}/archive")]
    public async Task<ApiResponse<bool>> Archive(Guid id, ArchiveProjectRequest request)
    {
        await service.ArchiveProjectAsync(UserId, id, request);
        return new(true);
    }
}
