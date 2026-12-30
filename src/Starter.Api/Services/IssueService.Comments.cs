using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    public async Task ChangeStatusAsync(Guid user, Guid id, StatusRequest request)
    {
        var row = await db.AccessibleIssues(user).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();
        if (request.Status is not { } status || !Enum.IsDefined(status))
            throw new ValidationException("Invalid status");
        if (row.Status == status) return;
        var before = Snapshot(row);
        var action = await ApplyStatusChangeAsync(row, user, status, request.Reason);
        row.Status = status;
        row.UpdatedAt = DateTime.UtcNow;
        await SaveWithHistory(row, user, action, before);
    }

    private static string Body(CommentRequest request)
    {
        var body = request.Body?.Trim();
        if (body is not { Length: >= 1 and <= 2000 })
            throw new ValidationException("Comment must contain 1 to 2000 characters");
        return body;
    }

    private IQueryable<IssueComment> Comments(Guid user, Guid id)
    {
        var visible = db.AccessibleIssues(user).Where(x => x.Id == id);
        return db.Set<IssueComment>().Where(c => c.IssueId == id && visible.Any());
    }

    public async Task<PagedResponse<CommentResponse>> CommentsAsync(Guid user, Guid id, int page)
    {
        const int size = 20;
        if (page < 1 || page > int.MaxValue / size) throw new ValidationException("Invalid page");
        if (!await db.AccessibleIssues(user).AnyAsync(x => x.Id == id)) throw new NotFoundException();
        var query = Comments(user, id);
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(c => new CommentResponse(c.Id, c.AuthorId, c.Author.Name, c.Body, c.CreatedAt, c.EditedAt))
            .ToListAsync();
        return new(total, page, size, items);
    }

    public async Task AddCommentAsync(Guid user, Guid id, CommentRequest request)
    {
        var issue = await db.AccessibleIssues(user).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException();
        Notify(id, user, "COMMENT", issue.CreatedBy, issue.AssigneeId);
        db.Add(new IssueComment { IssueId = id, AuthorId = user, Body = Body(request) });
        await SaveAndPublishNotificationsAsync();
    }

    public async Task EditCommentAsync(Guid user, Guid id, Guid commentId, CommentRequest request)
    {
        var body = Body(request);
        var count = await Comments(user, id).Where(c => c.Id == commentId && c.AuthorId == user)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Body, body)
                .SetProperty(c => c.EditedAt, DateTime.UtcNow));
        if (count == 0) throw new NotFoundException();
    }

    public async Task DeleteCommentAsync(Guid user, Guid id, Guid commentId)
    {
        var count = await Comments(user, id).Where(c => c.Id == commentId &&
            (c.AuthorId == user || db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN)))
            .ExecuteDeleteAsync();
        if (count == 0) throw new NotFoundException();
    }
}
