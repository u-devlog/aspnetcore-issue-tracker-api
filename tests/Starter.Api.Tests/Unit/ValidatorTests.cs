using Starter.Api.DTOs.Auth;
using Starter.Api.DTOs.Issues;
using Starter.Api.Validators;
using Xunit;

namespace Starter.Api.Tests.Unit;

public class ValidatorTests
{
    [Theory]
    [InlineData(0, 10, "title")]
    [InlineData(1, 101, "priority")]
    [InlineData(1, 10, "unsupported")]
    public void RejectsInvalidQueries(int page, int size, string sort)
    {
        var query = new IssueQueryRequest(page, size, SortBy: sort);
        Assert.False(new IssueQueryRequestValidator().Validate(query).IsValid);
    }

    [Theory]
    [InlineData("bad-email", "Example123!")]
    [InlineData("test@example.com", "short")]
    public void RejectsInvalidCredentials(string email, string password)
    {
        Assert.False(new LoginRequestValidator().Validate(new LoginRequest(email, password)).IsValid);
    }
}
