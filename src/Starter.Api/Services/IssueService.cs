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

public sealed class IssueService(AppDbContext db, IValidator<CreateIssueRequest> create,
    IValidator<UpdateIssueRequest> update, IValidator<IssueQueryRequest> queryRules) : IIssueService
{
    private IQueryable<Issue> Accessible(Guid user, bool write = false) =>
        db.Issues.Where(x => x.CreatedBy == user || (!write && x.AssigneeId == user)
            || db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN));

    private async Task<Issue> Editable(Guid user, Guid id) =>
        await Accessible(user, write: true).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();

    public async Task<IssueResponse> GetAsync(Guid user, Guid id)
    {
        var row = await Accessible(user).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();
        return IssueResponse.From(row);
    }

    public async Task<PagedResponse<IssueResponse>> ListAsync(Guid user, IssueQueryRequest search)
    {
        queryRules.ValidateAndThrow(search);
        var query = Accessible(user).AsNoTracking();
        if (search.Status != null) query = query.Where(x => x.Status == search.Status);
        if (search.Type != null) query = query.Where(x => x.Type == search.Type);
        if (search.Priority != null) query = query.Where(x => x.Priority == search.Priority);
        if (!string.IsNullOrWhiteSpace(search.Keyword))
        {
            var term = search.Keyword.Trim().ToLowerInvariant();
            query = query.Where(x => x.Title.ToLower().Contains(term)
                || (x.Description != null && x.Description.ToLower().Contains(term)));
        }
        var total = await query.CountAsync();
        IOrderedQueryable<Issue> Sort<T>(System.Linq.Expressions.Expression<Func<Issue,T>> field) =>
            search.SortOrder == "asc" ? query.OrderBy(field) : query.OrderByDescending(field);
        var sorted = search.SortBy switch
        {
            "title" => Sort(x => x.Title),
            "updatedAt" => Sort(x => x.UpdatedAt),
            "priority" => Sort(x => x.Priority == IssuePriority.HIGH ? 2 : x.Priority == IssuePriority.MEDIUM ? 1 : 0),
            _ => Sort(x => x.CreatedAt)
        };
        var items = await sorted.ThenBy(x => x.Id)
            .Skip((search.Page - 1) * search.PageSize).Take(search.PageSize).ToListAsync();
        return new(total, search.Page, search.PageSize, items.Select(IssueResponse.From).ToList());
    }

    public async Task<IssueResponse> CreateAsync(Guid user, CreateIssueRequest input)
    {
        create.ValidateAndThrow(input);
        await ValidateAssignee(input.AssigneeId);
        var row = new Issue { CreatedBy = user };
        row.Title = input.Title.Trim();
        row.Description = input.Description;
        row.Type = input.Type;
        row.Status = input.Status;
        row.Priority = input.Priority;
        row.AssigneeId = input.AssigneeId;
        row.UpdatedAt = DateTime.UtcNow;
        db.Issues.Add(row);
        await db.SaveChangesAsync();
        return IssueResponse.From(row);
    }

    public async Task<IssueResponse> UpdateAsync(Guid user, Guid id, UpdateIssueRequest input)
    {
        update.ValidateAndThrow(input);
        await ValidateAssignee(input.AssigneeId);
        var row = await Editable(user, id);
        row.Title = input.Title.Trim();
        row.Description = input.Description;
        row.Type = input.Type;
        row.Status = input.Status;
        row.Priority = input.Priority;
        row.AssigneeId = input.AssigneeId;
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return IssueResponse.From(row);
    }

    private async Task ValidateAssignee(Guid? id)
    {
        if (id.HasValue && !await db.Users.AnyAsync(x => x.Id == id))
            throw new ValidationException("Unknown assigneeId.");
    }

    public async Task DeleteAsync(Guid user, Guid id)
    {
        db.Issues.Remove(await Editable(user, id));
        await db.SaveChangesAsync();
    }
}
