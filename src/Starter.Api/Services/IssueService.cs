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
    private IQueryable<Issue> Manageable(Guid user) => db.AccessibleIssues(user, managementOnly: true);

    private async Task<Issue> Editable(Guid user, Guid id) =>
        await Manageable(user).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();

    public async Task<IssueResponse> GetAsync(Guid user, Guid id)
    {
        var row = await db.AccessibleIssues(user).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();
        return (await db.IssueResponsesAsync(user, [row]))[0];
    }

    public async Task<PagedResponse<IssueResponse>> ListAsync(Guid user, IssueQueryRequest search)
    {
        queryRules.ValidateAndThrow(search);
        if (cache is null || search.DeletedOnly) return await LoadAsync(user, search);
        return await cache.GetAsync(db, user, search, () => LoadAsync(user, search));
    }

    private async Task<PagedResponse<IssueResponse>> LoadAsync(Guid user, IssueQueryRequest search)
    {
        var query = db.OrderedIssues(user, search);
        var total = await query.CountAsync();
        var items = await query
            .Skip((search.Page - 1) * search.PageSize).Take(search.PageSize).ToListAsync();
        return new(total, search.Page, search.PageSize, await db.IssueResponsesAsync(user, items));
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
        return (await db.IssueResponsesAsync(user, [row]))[0];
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
        return (await db.IssueResponsesAsync(user, [row]))[0];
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
        return (await db.IssueResponsesAsync(user, [row]))[0];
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
