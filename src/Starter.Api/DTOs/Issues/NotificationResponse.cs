namespace Starter.Api.DTOs.Issues;

public sealed record NotificationResponse(Guid Id, Guid IssueId, string Title, string Kind,
    DateTime CreatedAt, bool IsRead);
public sealed record NotificationPage(int UnreadCount, bool HasMore, List<NotificationResponse> Items);
