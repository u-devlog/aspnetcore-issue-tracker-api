using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Entities;

namespace Starter.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<IssueHistory> History => Set<IssueHistory>();
    public DbSet<Issue> Issues => Set<Issue>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<IssueHistory>(history =>
        {
            history.ToTable("ISSUE_HISTORY");
            history.HasOne<Issue>().WithMany().HasForeignKey(x => x.IssueId);
            history.HasIndex(x => new { x.IssueId, x.Id });
            history.Property(x => x.Before).HasColumnType("jsonb");
            history.Property(x => x.After).HasColumnType("jsonb");
        });
        model.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        foreach (var property in model.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
            property.SetColumnName(JsonNamingPolicy.SnakeCaseUpper.ConvertName(property.Name));
    }
}
