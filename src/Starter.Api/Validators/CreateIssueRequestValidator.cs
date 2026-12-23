using FluentValidation;
using Starter.Api.DTOs.Issues;

namespace Starter.Api.Validators;

public sealed class CreateIssueRequestValidator : AbstractValidator<CreateIssueRequest>
{
    public CreateIssueRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(5000);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Status).Must(s => s is Enums.IssueStatus.OPEN or Enums.IssueStatus.IN_PROGRESS);
    }
}
