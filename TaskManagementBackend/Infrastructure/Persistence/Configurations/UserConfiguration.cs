using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users");
        b.HasKey(u => u.Id);

        b.Property(u => u.Name).IsRequired().HasMaxLength(100);
        b.Property(u => u.Email).IsRequired().HasMaxLength(200);
        b.Property(u => u.PasswordHash).IsRequired();
        b.Property(u => u.Role).HasConversion<int>();
        b.Property(u => u.CreatedAt);
        b.Property(u => u.IsDeleted).HasDefaultValue(false);

        b.HasIndex(u => u.Email).IsUnique();

        // Soft-delete query filter — deleted users are hidden from all queries.
        b.HasQueryFilter(u => !u.IsDeleted);

        b.HasMany(u => u.Tasks)
            .WithOne(t => t.User!)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasMany(u => u.RefreshTokens)
            .WithOne(t => t.User!)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
