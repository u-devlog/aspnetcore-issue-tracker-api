using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    private IQueryable<Project> VisibleProjects(Guid user)
    {
        var visible = db.AccessibleIssues(user);
        return db.Set<Project>().Where(p => p.OwnerId == user ||
            db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN) ||
            visible.Any(i => i.ProjectId == p.Id));
    }

    private IQueryable<Project> ManageableProjects(Guid user) =>
        db.Set<Project>().Where(p => p.OwnerId == user || db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN));

    private async Task ValidateProjectAsync(Guid user, Guid? id)
    {
        if (id.HasValue && !await VisibleProjects(user).AnyAsync(p => p.Id == id && p.ArchivedAt == null))
            throw new ValidationException("Project is unavailable.");
    }

    public async Task<List<ProjectResponse>> ProjectsAsync(Guid user)
    {
        var admin = await db.Users.AnyAsync(u => u.Id == user && u.Role == UserRole.ADMIN);
        var projects = await VisibleProjects(user).AsNoTracking()
            .OrderBy(p => p.ArchivedAt != null).ThenBy(p => p.Name).ThenBy(p => p.Id).ToListAsync();
        var counts = await db.AccessibleIssues(user).Where(i => i.ProjectId != null)
            .GroupBy(i => new { i.ProjectId, i.Status })
            .Select(g => new { g.Key.ProjectId, g.Key.Status, Count = g.Count() }).ToListAsync();
        var totals = counts.ToDictionary(x => (x.ProjectId!.Value, x.Status), x => x.Count);

        return projects.Select(p =>
        {
            int Count(IssueStatus status) => totals.GetValueOrDefault((p.Id, status));
            var open = Count(IssueStatus.OPEN);
            var progress = Count(IssueStatus.IN_PROGRESS);
            var review = Count(IssueStatus.IN_REVIEW);
            var done = Count(IssueStatus.DONE);
            return new ProjectResponse(p.Id, p.Name, p.Description, p.OwnerId, p.ArchivedAt,
                admin || p.OwnerId == user, open + progress + review + done, open, progress, review, done);
        }).ToList();
    }

    private static (string Name, string? Description) ProjectFields(ProjectRequest request)
    {
        var name = request.Name?.Trim();
        var description = request.Description?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100 || description?.Length > 1000)
            throw new ValidationException("Invalid project name or description.");
        return (name, string.IsNullOrEmpty(description) ? null : description);
    }

    public async Task<Guid> CreateProjectAsync(Guid user, ProjectRequest request)
    {
        var (name, description) = ProjectFields(request);
        var project = new Project { OwnerId = user, Name = name, Description = description };
        db.Add(project);
        await db.SaveChangesAsync();
        return project.Id;
    }

    public async Task UpdateProjectAsync(Guid user, Guid id, ProjectRequest request)
    {
        var (name, description) = ProjectFields(request);
        var count = await ManageableProjects(user).Where(p => p.Id == id && p.ArchivedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, name).SetProperty(p => p.Description, description));
        if (count == 0) throw new NotFoundException();
    }

    public async Task ArchiveProjectAsync(Guid user, Guid id, ArchiveProjectRequest request)
    {
        if (request.Archived is not bool archive) throw new ValidationException("Archive status is required.");
        var now = DateTime.UtcNow;
        var count = await ManageableProjects(user).Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ArchivedAt, p => archive ? p.ArchivedAt ?? now : null));
        if (count == 0) throw new NotFoundException();
    }
}
