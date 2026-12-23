using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Starter.Api.Entities;

namespace Starter.Api.Data.Configurations;

public sealed class IssueConfiguration : IEntityTypeConfiguration<Issue>
{
    public void Configure(EntityTypeBuilder<Issue> builder)
    {
        builder.ToTable("ISSUES");
        builder.HasQueryFilter(x => x.DeletedAt == null);
        builder.Property(x => x.UpdatedAt).IsConcurrencyToken();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AssigneeId);
        builder.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId);
        builder.Property(x => x.Type).HasConversion<string>();
        builder.Property(x => x.Status).HasConversion<string>();
        builder.Property(x => x.ReviewReason).HasMaxLength(500);
        builder.Property(x => x.Priority).HasConversion<string>();
    }
}
