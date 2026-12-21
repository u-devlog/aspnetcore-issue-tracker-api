using FluentValidation;
using Starter.Api.DTOs.Issues;

namespace Starter.Api.Validators;

public sealed class IssueQueryRequestValidator : AbstractValidator<IssueQueryRequest>
{
    public IssueQueryRequestValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 1000000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Keyword).MaximumLength(150);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.SortBy).Must(s => s is "createdAt" or "updatedAt" or "title" or "priority" or "dueDate");
        RuleFor(x => x.SortOrder).Must(s => s is "asc" or "desc");
    }
}
