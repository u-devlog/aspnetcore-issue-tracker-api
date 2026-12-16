using System.Text.Json;

namespace Starter.Api.Entities;

public sealed class IssueHistory
{
    public long Id { get; set; }
    public Guid IssueId { get; init; }
    public Guid ChangedBy { get; init; }
    public DateTime ChangedAt { get; init; }
    public required string Action { get; init; }
    public JsonElement? Before { get; init; }
    public JsonElement After { get; init; }
}
