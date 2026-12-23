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
        model.Entity<RecurringTask>(task =>
        {
            task.ToTable("RECURRING_TASKS");
            task.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
            task.HasOne<User>().WithMany().HasForeignKey(x => x.AssigneeId);
            task.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId);
            task.Property(x => x.Type).HasConversion<string>();
            task.Property(x => x.Priority).HasConversion<string>();
            task.Property(x => x.Frequency).HasConversion<string>();
            task.Property(x => x.UpdatedAt).IsConcurrencyToken();
            task.HasIndex(x => new { x.Active, x.NextDate }).HasDatabaseName("IX_RECURRING_TASKS_DUE");
        });
        model.Entity<Project>(project =>
        {
            project.ToTable("PROJECTS");
            project.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
            project.Property(x => x.Name).HasMaxLength(100);
            project.Property(x => x.Description).HasMaxLength(1000);
        });
        model.Entity<IssueAttachment>(attachment =>
        {
            attachment.ToTable("ISSUE_ATTACHMENTS");
            attachment.HasOne<Issue>().WithMany().HasForeignKey(x => x.IssueId);
            attachment.HasOne<User>().WithMany().HasForeignKey(x => x.UploaderId)
                .OnDelete(DeleteBehavior.Restrict);
            attachment.Property(x => x.FileName).HasMaxLength(255);
            attachment.Property(x => x.ContentType).HasMaxLength(100);
            attachment.HasIndex(x => new { x.IssueId, x.CreatedAt, x.Id })
                .HasDatabaseName("IX_ISSUE_ATTACHMENTS_ORDER");
        });
        model.Entity<ChecklistItem>(item =>
        {
            item.ToTable("CHECKLIST_ITEMS");
            item.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            item.Property(x => x.Title).HasMaxLength(200);
            item.HasIndex(x => new { x.UserId, x.TaskDate, x.CreatedAt, x.Id })
                .HasDatabaseName("IX_CHECKLIST_ITEMS_USER_DATE");
        });
        model.Entity<Notification>(notification =>
        {
            notification.ToTable("NOTIFICATIONS");
            notification.HasOne<User>().WithMany().HasForeignKey(x => x.RecipientId);
            notification.HasOne(x => x.Issue).WithMany().HasForeignKey(x => x.IssueId);
            notification.HasQueryFilter(x => x.Issue.DeletedAt == null);
        });
        model.Entity<IssueComment>(comment =>
        {
            comment.ToTable("ISSUE_COMMENTS");
            comment.HasOne<Issue>().WithMany().HasForeignKey(x => x.IssueId);
            comment.HasOne(x => x.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
            comment.Property(x => x.Body).HasMaxLength(2000);
        });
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
