using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.DTOs.Issues;
using Starter.Api.DTOs.Users;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    private DateOnly RecurringToday => (recurringClock ?? throw new InvalidOperationException("Recurring clock unavailable.")).Today;

    private IQueryable<RecurringTask> ManageableRecurring(Guid user) =>
        db.Set<RecurringTask>().Where(t => t.OwnerId == user || db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN));

    public async Task<List<RecurringTaskResponse>> RecurringTasksAsync(Guid user)
    {
        var rows = await ManageableRecurring(user).AsNoTracking()
            .OrderByDescending(t => t.Active).ThenBy(t => t.NextDate).ThenBy(t => t.Id).ToListAsync();
        var admin = await db.Users.AnyAsync(u => u.Id == user && u.Role == UserRole.ADMIN);
        var assignees = rows.Where(t => t.AssigneeId.HasValue).Select(t => t.AssigneeId!.Value).Distinct().ToArray();
        var labels = await db.Users.Where(u => assignees.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => AssigneeResponse.From(u, user, admin));
        var projects = rows.Where(t => t.ProjectId.HasValue).Select(t => t.ProjectId!.Value).Distinct().ToArray();
        var names = await db.Set<Project>().Where(p => projects.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name);
        return rows.Select(t => new RecurringTaskResponse(t.Id, t.OwnerId, t.Title, t.Description,
            t.Type, t.Priority, t.AssigneeId, t.AssigneeId is Guid a ? labels.GetValueOrDefault(a) : null,
            t.ProjectId, t.ProjectId is Guid p ? names.GetValueOrDefault(p) : null, t.Frequency,
            t.StartDate, t.NextDate, t.Active)).ToList();
    }

    private static void ValidateRecurringRequest(RecurringTaskRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 150 ||
            request.Description?.Length > 5000 || request.Type is not { } type || !Enum.IsDefined(type) ||
            request.Priority is not { } priority || !Enum.IsDefined(priority) ||
            request.Frequency is not { } frequency || !Enum.IsDefined(frequency) || request.StartDate == null)
            throw new ValidationException("Invalid recurring task.");
    }

    private static void AssignRecurringFields(RecurringTask row, RecurringTaskRequest request)
    {
        row.Title = request.Title!.Trim();
        row.Description = request.Description;
        row.Type = request.Type!.Value;
        row.Priority = request.Priority!.Value;
        row.AssigneeId = request.AssigneeId;
        row.ProjectId = request.ProjectId;
        row.Frequency = request.Frequency!.Value;
        row.StartDate = request.StartDate!.Value;
        row.UpdatedAt = DateTime.UtcNow;
    }

    private static void ResetNextDate(RecurringTask row, DateOnly today)
    {
        row.NextDate = RecurringSchedule.FirstOnOrAfter(row.StartDate, row.Frequency, today);
        if (row.NextDate == null) row.Active = false;
    }

    public async Task<Guid> CreateRecurringTaskAsync(Guid user, RecurringTaskRequest request)
    {
        ValidateRecurringRequest(request);
        await ValidateAssignee(request.AssigneeId);
        await ValidateProjectAsync(user, request.ProjectId);
        var row = new RecurringTask { OwnerId = user, Title = request.Title!.Trim() };
        AssignRecurringFields(row, request);
        ResetNextDate(row, RecurringToday);
        db.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    }

    public async Task UpdateRecurringTaskAsync(Guid user, Guid id, RecurringTaskRequest request)
    {
        ValidateRecurringRequest(request);
        var row = await ManageableRecurring(user).SingleOrDefaultAsync(t => t.Id == id) ?? throw new NotFoundException();
        await ValidateAssignee(request.AssigneeId);
        if (row.ProjectId != request.ProjectId) await ValidateProjectAsync(user, request.ProjectId);
        var scheduleChanged = row.Frequency != request.Frequency || row.StartDate != request.StartDate;
        AssignRecurringFields(row, request);
        if (scheduleChanged) ResetNextDate(row, RecurringToday);
        await db.SaveChangesAsync();
    }

    private async Task<bool> ProjectIsActiveAsync(Guid? projectId, CancellationToken ct = default) =>
        !projectId.HasValue || await db.Set<Project>().AnyAsync(p => p.Id == projectId && p.ArchivedAt == null, ct);

    public async Task ActivateRecurringTaskAsync(Guid user, Guid id, RecurringTaskActivation request)
    {
        if (request.Active is not bool active) throw new ValidationException("Active status is required.");
        var row = await ManageableRecurring(user).SingleOrDefaultAsync(t => t.Id == id) ?? throw new NotFoundException();
        if (row.Active == active) return;
        if (active && !await ProjectIsActiveAsync(row.ProjectId))
            throw new ValidationException("Restore the project before resuming the schedule.");

        row.Active = active;
        if (active) ResetNextDate(row, RecurringToday);
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task<int> GenerateRecurringTasksAsync(DateOnly today, CancellationToken cancellationToken = default)
    {
        var generated = 0;
        // Small batches keep catch-up work bounded. Every occurrence and schedule advance share one transaction.
        for (var attempt = 0; attempt < 100; attempt++)
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var schedules = await db.Set<RecurringTask>().FromSqlInterpolated($"""
                SELECT * FROM "RECURRING_TASKS"
                WHERE "ACTIVE" = true AND "NEXT_DATE" <= {today}
                ORDER BY "NEXT_DATE", "ID" LIMIT 1 FOR UPDATE SKIP LOCKED
                """).ToListAsync(cancellationToken);
            var schedule = schedules.FirstOrDefault();
            if (schedule?.NextDate is not DateOnly occurrence) break;
            if (!await ProjectIsActiveAsync(schedule.ProjectId, cancellationToken))
            {
                schedule.Active = false;
                schedule.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                continue;
            }

            var exists = await db.Issues.IgnoreQueryFilters().AnyAsync(
                i => i.RecurringTaskId == schedule.Id && i.OccurrenceDate == occurrence, cancellationToken);
            if (!exists)
            {
                var issue = new Issue
                {
                    CreatedBy = schedule.OwnerId, Title = schedule.Title, Description = schedule.Description,
                    Type = schedule.Type, Priority = schedule.Priority, Status = IssueStatus.OPEN,
                    AssigneeId = schedule.AssigneeId, ProjectId = schedule.ProjectId, DueDate = occurrence,
                    RecurringTaskId = schedule.Id, OccurrenceDate = occurrence
                };
                db.Issues.Add(issue);
                TrackHistory(issue, schedule.OwnerId, "CREATE", null);
            }
            schedule.NextDate = RecurringSchedule.After(schedule.StartDate, schedule.Frequency, occurrence);
            if (schedule.NextDate == null) schedule.Active = false;
            schedule.UpdatedAt = DateTime.UtcNow;
            var recipients = await SaveNotificationChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            if (!exists) generated++;
            if (notificationPublisher != null)
            {
                await notificationPublisher.PublishAsync(recipients);
                if (!exists)
                    await notificationPublisher.PublishIssuesChangedAsync(schedule.AssigneeId is Guid assignee
                        ? [schedule.OwnerId, assignee] : [schedule.OwnerId]);
            }
        }
        return generated;
    }
}
