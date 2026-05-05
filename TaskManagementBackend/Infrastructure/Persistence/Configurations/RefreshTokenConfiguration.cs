using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Infrastructure.Persistence.Configurations;

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("RefreshTokens");
        b.HasKey(t => t.Id);

        b.Property(t => t.Token).IsRequired().HasMaxLength(200);
        b.Property(t => t.ReplacedByToken).HasMaxLength(200);

        b.HasIndex(t => t.Token).IsUnique();
        b.HasIndex(t => t.UserId);

        b.Ignore(t => t.IsExpired);
        b.Ignore(t => t.IsRevoked);
        b.Ignore(t => t.IsActive);

        // Match the User soft-delete filter — refresh tokens of deleted users
        // should not be usable to mint new access tokens.
        b.HasQueryFilter(t => t.User != null && !t.User.IsDeleted);
    }
}
