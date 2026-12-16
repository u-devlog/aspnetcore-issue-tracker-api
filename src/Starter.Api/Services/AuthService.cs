using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Starter.Api.Common.Exceptions;
using Starter.Api.Common.Settings;
using Starter.Api.Data;
using Starter.Api.DTOs.Auth;
using Starter.Api.Entities;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Services;

public sealed class AuthService(AppDbContext db, ITokenService tokens, JwtSettings settings,
    IPasswordHasher<User> hasher, IValidator<RegisterRequest> registration, IValidator<LoginRequest> login)
    : IAuthService
{
    public async Task<Guid> RegisterAsync(RegisterRequest input)
    {
        registration.ValidateAndThrow(input);
        var user = new User { Email = Normalize(input.Email), Name = input.Name.Trim() };
        user.PasswordHash = hasher.HashPassword(user, input.Password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            throw new ConflictException();
        }
        return user.Id;
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest input)
    {
        login.ValidateAndThrow(input);
        var email = Normalize(input.Email);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Email == email);
        if (user == null || hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password)
            == PasswordVerificationResult.Failed) throw new UnauthorizedAccessException();

        return await IssueAsync(db.Users.Where(x => x.Id == user.Id), user.Id);
    }

    public async Task<TokenResponse> RefreshAsync(RefreshTokenRequest input)
    {
        var digest = Digest(input);
        var target = db.Users.Where(x => x.RefreshHash == digest && x.RefreshExpires > DateTime.UtcNow);
        var id = await target.Select(x => (Guid?)x.Id).SingleOrDefaultAsync()
            ?? throw new UnauthorizedAccessException();
        return await IssueAsync(target, id);
    }

    public Task LogoutAsync(RefreshTokenRequest input)
    {
        var digest = Digest(input);
        return db.Users.Where(x => x.RefreshHash == digest).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.RefreshHash, (string?)null)
            .SetProperty(x => x.RefreshExpires, (DateTime?)null));
    }

    private async Task<TokenResponse> IssueAsync(IQueryable<User> target, Guid id)
    {
        var now = DateTime.UtcNow;
        var result = tokens.Create(id, now);
        var digest = tokens.Hash(result.RefreshToken);
        var expires = now.AddDays(settings.RefreshDays);
        // Keep the previous hash in the UPDATE predicate to prevent concurrent reuse.
        var count = await target.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.RefreshHash, digest)
            .SetProperty(x => x.RefreshExpires, expires));
        if (count != 1) throw new UnauthorizedAccessException();
        return result;
    }

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();

    private string Digest(RefreshTokenRequest input) => input.RefreshToken?.Length == 64
        ? tokens.Hash(input.RefreshToken) : throw new UnauthorizedAccessException();
}
