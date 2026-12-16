using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Starter.Api.Entities;

namespace Starter.Api.Data.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("USERS");
        builder.Property(x => x.Role).HasConversion<string>().HasDefaultValue(Enums.UserRole.USER);
        builder.HasIndex(x => x.Email).IsUnique();
        builder.HasIndex(x => x.RefreshHash).IsUnique();
    }
}
