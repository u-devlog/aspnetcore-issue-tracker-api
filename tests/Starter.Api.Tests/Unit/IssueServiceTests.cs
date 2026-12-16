using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;
using Starter.Api.Services;
using Starter.Api.Validators;
using Xunit;

namespace Starter.Api.Tests.Unit;

public class IssueServiceTests
{
    [Fact]
    public async Task RejectsBlankTitleBeforeDatabaseAccess()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        var service = new IssueService(db, new CreateIssueRequestValidator(),
            new UpdateIssueRequestValidator(), new IssueQueryRequestValidator());
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(Guid.NewGuid(), new(" ", null, default, default, default, null)));
    }
}
