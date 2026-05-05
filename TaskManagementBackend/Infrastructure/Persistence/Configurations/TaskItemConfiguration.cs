using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Infrastructure.Persistence.Configurations;

public class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> b)
    {
        b.ToTable("Tasks");
        b.HasKey(t => t.Id);

        b.Property(t => t.Title).IsRequired().HasMaxLength(200);
        b.Property(t => t.Description).HasMaxLength(2000);
        b.Property(t => t.Status).HasConversion<int>();
        b.Property(t => t.Priority).HasConversion<int>();
        b.Property(t => t.CreatedAt);

        b.HasIndex(t => t.UserId);
        b.HasIndex(t => new { t.UserId, t.Title, t.CreatedAt });

        // Match the User soft-delete filter so tasks of deleted users are hidden too.
        b.HasQueryFilter(t => t.User != null && !t.User.IsDeleted);
    }
}
