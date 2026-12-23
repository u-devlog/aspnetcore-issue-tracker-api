using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    private async Task<string> ApplyStatusChangeAsync(Issue row, Guid user, IssueStatus target, string? reason = null)
    {
        if (row.Status == target) return "UPDATE";
        var admin = await db.Users.AnyAsync(u => u.Id == user && u.Role == UserRole.ADMIN);
        var canReview = admin || row.CreatedBy == user;
        var canSubmit = admin || row.AssigneeId == user || (row.AssigneeId == null && canReview);

        if (row.Status == IssueStatus.IN_REVIEW)
        {
            if (!canReview) throw new NotFoundException();
            if (target == IssueStatus.DONE)
            {
                row.ReviewReason = null;
                return "APPROVE";
            }
            if (target == IssueStatus.IN_PROGRESS)
            {
                var value = reason?.Trim();
                if (string.IsNullOrEmpty(value) || value.Length > 500)
                    throw new ValidationException("Rejection reason must contain 1 to 500 characters.");
                row.ReviewReason = value;
                return "REJECT";
            }
            throw new ValidationException("Review must be approved or rejected.");
        }

        if (target == IssueStatus.IN_REVIEW)
        {
            if (!canSubmit) throw new NotFoundException();
            if (row.Status != IssueStatus.IN_PROGRESS)
                throw new ValidationException("Only in-progress issues can be submitted for review.");
            row.ReviewReason = null;
            return "REVIEW_REQUEST";
        }

        if (target == IssueStatus.DONE)
            throw new ValidationException("Only issues awaiting review can be approved.");

        if (row.Status == IssueStatus.DONE && !canReview)
            throw new NotFoundException();

        return "UPDATE";
    }
}
