using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moq;
using Starter.Api.Common.Settings;
using Starter.Api.Data;
using Starter.Api.Entities;
using Starter.Api.Services;
using Starter.Api.Services.Interfaces;
using Starter.Api.Validators;
using Xunit;

namespace Starter.Api.Tests.Unit;

public class AuthServiceTests
{
    [Fact]
    public async Task RejectsMalformedRefreshBeforeHashOrDatabaseAccess()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        var tokens = new Mock<ITokenService>(MockBehavior.Strict);
        var auth = new AuthService(db, tokens.Object, new JwtSettings(), new PasswordHasher<User>(),
            new RegisterRequestValidator(), new LoginRequestValidator());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => auth.RefreshAsync(new("short")));
        tokens.VerifyNoOtherCalls();
    }
}
