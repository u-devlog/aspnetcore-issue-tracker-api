namespace Starter.Api.DTOs.Issues;

public sealed record CreateChecklistItemRequest(DateOnly? TaskDate, string? Title);
public sealed record RenameChecklistItemRequest(string? Title);
public sealed record CompleteChecklistItemRequest(bool? IsCompleted);
public sealed record ChecklistItemResponse(Guid Id, DateOnly TaskDate, string Title, bool IsCompleted);
