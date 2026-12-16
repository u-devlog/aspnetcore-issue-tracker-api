using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;

namespace Starter.Api.Services.Interfaces;

public interface IIssueService
{
    Task<IssueResponse> GetAsync(Guid user, Guid id);
    Task<PagedResponse<IssueResponse>> ListAsync(Guid user, IssueQueryRequest search);
    Task<IssueResponse> CreateAsync(Guid user, CreateIssueRequest input);
    Task<IssueResponse> UpdateAsync(Guid user, Guid id, UpdateIssueRequest input);
    Task<IssueResponse> RestoreAsync(Guid user, Guid id);
    Task<PagedResponse<Entities.IssueHistory>> HistoryAsync(Guid user, Guid id, int page, int pageSize);
    Task DeleteAsync(Guid user, Guid id);
}
