using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.Data;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;

namespace Starter.Api.Services;

public sealed class ChecklistService(AppDbContext db)
{
    private IQueryable<ChecklistItem> Mine(Guid user) =>
        db.Set<ChecklistItem>().Where(x => x.UserId == user);

    private static string ValidateTitle(string? title)
    {
        var value = title?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > 200)
            throw new ValidationException("Checklist title must contain 1 to 200 characters.");
        return value;
    }

    public Task<List<ChecklistItemResponse>> ListAsync(Guid user, DateOnly date) =>
        Mine(user).AsNoTracking().Where(x => x.TaskDate == date)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new ChecklistItemResponse(x.Id, x.TaskDate, x.Title, x.IsCompleted))
            .ToListAsync();

    public async Task<ChecklistItemResponse> CreateAsync(Guid user, CreateChecklistItemRequest request)
    {
        if (request.TaskDate is not DateOnly date)
            throw new ValidationException("Checklist date is required.");

        var row = new ChecklistItem
        {
            UserId = user, TaskDate = date, Title = ValidateTitle(request.Title)
        };
        db.Add(row);
        await db.SaveChangesAsync();
        return new ChecklistItemResponse(row.Id, row.TaskDate, row.Title, row.IsCompleted);
    }

    public async Task RenameAsync(Guid user, Guid id, RenameChecklistItemRequest request)
    {
        var title = ValidateTitle(request.Title);
        var count = await Mine(user).Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Title, title));
        if (count == 0) throw new NotFoundException();
    }

    public async Task CompleteAsync(Guid user, Guid id, CompleteChecklistItemRequest request)
    {
        if (request.IsCompleted is not bool completed)
            throw new ValidationException("Completion status is required.");

        var count = await Mine(user).Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsCompleted, completed));
        if (count == 0) throw new NotFoundException();
    }

    public async Task DeleteAsync(Guid user, Guid id)
    {
        var count = await Mine(user).Where(x => x.Id == id).ExecuteDeleteAsync();
        if (count == 0) throw new NotFoundException();
    }
}
