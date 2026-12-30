using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

internal static class IssueQueries
{
    // Requesters and admins manage issues. Assignees can also view, comment and change status.
    public static IQueryable<Issue> AccessibleIssues(this AppDbContext db, Guid user, bool managementOnly = false) =>
        db.Issues.Where(x => x.CreatedBy == user || (!managementOnly && x.AssigneeId == user)
            || db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN));

    public static IOrderedQueryable<Issue> OrderedIssues(this AppDbContext db, Guid user, IssueQueryRequest search)
    {
        var query = search.DeletedOnly
            ? db.AccessibleIssues(user, managementOnly: true).IgnoreQueryFilters().Where(x => x.DeletedAt != null)
            : db.AccessibleIssues(user);
        query = query.AsNoTracking();
        if (search.ProjectId.HasValue) query = query.Where(x => x.ProjectId == search.ProjectId);
        if (search.AssignedToMe) query = query.Where(x => x.AssigneeId == user);
        if (search.Status != null) query = query.Where(x => x.Status == search.Status);
        if (search.Type != null) query = query.Where(x => x.Type == search.Type);
        if (search.Priority != null) query = query.Where(x => x.Priority == search.Priority);
        if (!string.IsNullOrWhiteSpace(search.Keyword))
        {
            var term = search.Keyword.Trim().ToLowerInvariant();
            query = query.Where(x => x.Title.ToLower().Contains(term)
                || (x.Description != null && x.Description.ToLower().Contains(term)));
        }
        IOrderedQueryable<Issue> Sort<T>(System.Linq.Expressions.Expression<Func<Issue,T>> field) =>
            search.SortOrder == "asc" ? query.OrderBy(field) : query.OrderByDescending(field);
        var sorted = search.SortBy switch
        {
            "dueDate" => search.SortOrder == "asc"
                ? query.OrderBy(x => x.DueDate == null).ThenBy(x => x.DueDate)
                : query.OrderBy(x => x.DueDate == null).ThenByDescending(x => x.DueDate),
            "title" => Sort(x => x.Title),
            "updatedAt" => Sort(x => x.UpdatedAt),
            "priority" => Sort(x => x.Priority == IssuePriority.HIGH ? 2 : x.Priority == IssuePriority.MEDIUM ? 1 : 0),
            _ => Sort(x => x.CreatedAt)
        };
        return sorted.ThenBy(x => x.Id);
    }

    public static async Task<List<IssueResponse>> IssueResponsesAsync(this AppDbContext db, Guid viewer, List<Issue> rows)
    {
        if (rows.Count == 0) return [];
        var ids = rows.Select(r => r.CreatedBy)
            .Union(rows.Where(r => r.AssigneeId.HasValue).Select(r => r.AssigneeId!.Value)).ToArray();

        var admin = await db.Users.AnyAsync(u => u.Id == viewer && u.Role == UserRole.ADMIN);
        var labels = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => DTOs.Users.AssigneeResponse.From(u, viewer, admin));
        var projectIds = rows.Where(x => x.ProjectId.HasValue).Select(x => x.ProjectId!.Value).Distinct().ToArray();
        var names = await db.Set<Project>().Where(p => projectIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name);
        return rows.Select(row => IssueResponse.From(row) with
        {
            ProjectName = row.ProjectId is Guid projectId ? names.GetValueOrDefault(projectId) : null,
            Requester = labels.GetValueOrDefault(row.CreatedBy),
            Assignee = row.AssigneeId is Guid id ? labels.GetValueOrDefault(id) : null
        }).ToList();
    }
}
