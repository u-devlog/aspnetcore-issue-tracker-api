using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.Common.Responses;
using Starter.Api.Data;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Enums;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Services;

public sealed partial class IssueService(AppDbContext db, IValidator<CreateIssueRequest> create,
    IValidator<UpdateIssueRequest> update, IValidator<IssueQueryRequest> queryRules,
    IssueListCache? cache = null, AttachmentStorage? attachments = null, NotificationPublisher? notificationPublisher = null, RecurringClock? recurringClock = null) : IIssueService
{
    // Requesters and admins manage issues. Assignees can also view, comment and change status.
    private IQueryable<Issue> Manageable(Guid user) => Accessible(user, managementOnly: true);

    private IQueryable<Issue> Accessible(Guid user, bool managementOnly = false) =>
        db.Issues.Where(x => x.CreatedBy == user || (!managementOnly && x.AssigneeId == user)
            || db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN));

    private async Task<Issue> Editable(Guid user, Guid id) =>
        await Manageable(user).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();

    private async Task<List<IssueResponse>> ResponsesAsync(Guid viewer, List<Issue> rows)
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

    public async Task<IssueResponse> GetAsync(Guid user, Guid id)
    {
        var row = await Accessible(user).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();
        return (await ResponsesAsync(user, [row]))[0];
    }

    public async Task<PagedResponse<IssueResponse>> ListAsync(Guid user, IssueQueryRequest search)
    {
        queryRules.ValidateAndThrow(search);
        if (cache is null || search.DeletedOnly) return await LoadAsync(user, search);
        return await cache.GetAsync(db, user, search, () => LoadAsync(user, search));
    }

    private IOrderedQueryable<Issue> OrderedIssues(Guid user, IssueQueryRequest search)
    {
        var query = search.DeletedOnly
            ? Manageable(user).IgnoreQueryFilters().Where(x => x.DeletedAt != null)
            : Accessible(user);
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

    private async Task<PagedResponse<IssueResponse>> LoadAsync(Guid user, IssueQueryRequest search)
    {
        var query = OrderedIssues(user, search);
        var total = await query.CountAsync();
        var items = await query
            .Skip((search.Page - 1) * search.PageSize).Take(search.PageSize).ToListAsync();
        return new(total, search.Page, search.PageSize, await ResponsesAsync(user, items));
    }

    public async Task<IssueResponse> CreateAsync(Guid user, CreateIssueRequest input)
    {
        create.ValidateAndThrow(input);
        await ValidateAssignee(input.AssigneeId);
        await ValidateProjectAsync(user, input.ProjectId);
        var row = new Issue { CreatedBy = user };
        row.Title = input.Title.Trim();
        row.Description = input.Description;
        row.Type = input.Type;
        row.Status = input.Status;
        row.Priority = input.Priority;
        row.AssigneeId = input.AssigneeId;
        row.ProjectId = input.ProjectId;
        row.DueDate = input.DueDate;
        row.UpdatedAt = DateTime.UtcNow;
        db.Issues.Add(row);
        await SaveWithHistory(row, user, "CREATE", null);
        return (await ResponsesAsync(user, [row]))[0];
    }

    public async Task<IssueResponse> UpdateAsync(Guid user, Guid id, UpdateIssueRequest input)
    {
        update.ValidateAndThrow(input);
        await ValidateAssignee(input.AssigneeId);
        var row = await Editable(user, id);
        if (input.ProjectId != row.ProjectId) await ValidateProjectAsync(user, input.ProjectId);
        if (row.Status != input.Status && (row.Status == IssueStatus.IN_REVIEW || input.Status == IssueStatus.IN_REVIEW))
            throw new ValidationException("Use the status endpoint for review transitions.");
        if (row.Status == IssueStatus.IN_REVIEW && input.AssigneeId != row.AssigneeId)
            throw new ValidationException("Reject the review before changing the assignee.");
        var before = Snapshot(row);
        var action = await ApplyStatusChangeAsync(row, user, input.Status);
        row.Title = input.Title.Trim();
        row.Description = input.Description;
        row.Type = input.Type;
        row.Status = input.Status;
        row.Priority = input.Priority;
        row.AssigneeId = input.AssigneeId;
        row.ProjectId = input.ProjectId;
        row.DueDate = input.DueDate;
        row.UpdatedAt = DateTime.UtcNow;
        await SaveWithHistory(row, user, action, before);
        return (await ResponsesAsync(user, [row]))[0];
    }

    private async Task ValidateAssignee(Guid? id)
    {
        if (id.HasValue && !await db.Users.AnyAsync(x => x.Id == id))
            throw new ValidationException("Unknown assigneeId.");
    }

    public async Task DeleteAsync(Guid user, Guid id)
    {
        var row = await Editable(user, id);
        var before = Snapshot(row);
        row.DeletedAt = row.UpdatedAt = DateTime.UtcNow;
        await SaveWithHistory(row, user, "DELETE", before);
    }

    public async Task<IssueResponse> RestoreAsync(Guid user, Guid id)
    {
        var row = await Manageable(user).IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt != null)
            ?? throw new NotFoundException();
        var before = Snapshot(row);
        row.DeletedAt = null;
        row.UpdatedAt = DateTime.UtcNow;
        await SaveWithHistory(row, user, "RESTORE", before);
        return (await ResponsesAsync(user, [row]))[0];
    }

    public async Task<PagedResponse<IssueHistory>> HistoryAsync(Guid user, Guid id, int page, int pageSize)
    {
        if (page is < 1 or > 1000000 || pageSize is < 1 or > 100)
            throw new ValidationException("Invalid pagination.");
        if (!await Manageable(user).IgnoreQueryFilters().AnyAsync(x => x.Id == id))
            throw new NotFoundException();

        var query = db.History.AsNoTracking().Where(x => x.IssueId == id);
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new(total, page, pageSize, items);
    }

    private static JsonElement Snapshot(Issue row) => JsonSerializer.SerializeToElement(new
    {
        row.Title, row.Description, row.AssigneeId, row.DueDate, row.DeletedAt, row.ReviewReason, row.ProjectId, row.RecurringTaskId, row.OccurrenceDate,
        type = row.Type.ToString(), status = row.Status.ToString(), priority = row.Priority.ToString()
    }, JsonSerializerOptions.Web);

    private async Task SaveWithHistory(Issue row, Guid user, string action, JsonElement? before)
    {
        TrackHistory(row, user, action, before);
        await SaveAndPublishNotificationsAsync();
    }

    private void TrackHistory(Issue row, Guid user, string action, JsonElement? before)
    {
        var entry = db.Entry(row);
        if (row.AssigneeId is Guid recipient &&
            (action == "CREATE" || entry.Property(x => x.AssigneeId).OriginalValue != recipient))
            Notify(row.Id, user, "ASSIGNED", recipient);
        if (entry.Property(x => x.Status).OriginalValue != row.Status)
        {
            switch (action)
            {
                case "REVIEW_REQUEST": Notify(row.Id, user, "REVIEW_REQUEST", row.CreatedBy); break;
                case "APPROVE": Notify(row.Id, user, "APPROVED", row.CreatedBy, row.AssigneeId); break;
                case "REJECT": Notify(row.Id, user, "REJECTED", row.CreatedBy, row.AssigneeId); break;
                default: Notify(row.Id, user, "STATUS", row.CreatedBy); break;
            }
        }

        db.History.Add(new IssueHistory
        {
            IssueId = row.Id, ChangedBy = user, ChangedAt = row.UpdatedAt,
            Action = action, Before = before, After = Snapshot(row)
        });
    }
}
