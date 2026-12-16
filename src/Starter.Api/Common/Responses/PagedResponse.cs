namespace Starter.Api.Common.Responses;

public sealed record PagedResponse<T>(int Total, int PageNumber, int PageSize, List<T> Items);
