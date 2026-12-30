using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    private void Notify(Guid issueId, Guid actor, string kind, params Guid?[] recipients)
    {
        foreach (var recipient in recipients.Distinct())
            if (recipient is Guid id && id != actor)
                db.Add(new Notification { RecipientId = id, IssueId = issueId, Kind = kind });
    }

    private async Task SaveAndPublishNotificationsAsync()
    {
        var recipients = await SaveNotificationChangesAsync();
        if (notificationPublisher != null) await notificationPublisher.PublishAsync(recipients);
    }

    private async Task<Guid[]> SaveNotificationChangesAsync(CancellationToken cancellationToken = default)
    {
        var recipients = db.ChangeTracker.Entries<Notification>()
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Entity.RecipientId).Distinct().ToArray();
        await db.SaveChangesAsync(cancellationToken);
        return recipients;
    }

    private IQueryable<Notification> Inbox(Guid user)
    {
        var issues = db.AccessibleIssues(user);
        return db.Set<Notification>().Where(n => n.RecipientId == user &&
            issues.Any(i => i.Id == n.IssueId));
    }

    public async Task<NotificationPage> NotificationsAsync(Guid user, int page)
    {
        const int size = 10;
        if (page is < 1 or > 1000000) throw new ValidationException("Invalid page");
        var inbox = Inbox(user);
        var unread = await inbox.CountAsync(n => !n.IsRead);
        var rows = await inbox.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip((page - 1) * size).Take(size + 1)
            .Select(n => new NotificationResponse(n.Id, n.IssueId, n.Issue.Title, n.Kind, n.CreatedAt, n.IsRead))
            .ToListAsync();
        return new(unread, rows.Count > size, rows.Take(size).ToList());
    }

    public async Task ReadNotificationAsync(Guid user, Guid id)
    {
        var count = await Inbox(user).Where(n => n.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        if (count == 0) throw new NotFoundException();
        if (notificationPublisher != null) await notificationPublisher.PublishAsync([user]);
    }
}
