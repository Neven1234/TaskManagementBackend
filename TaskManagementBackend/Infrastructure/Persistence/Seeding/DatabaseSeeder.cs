using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaskManagementBackend.Application.Interfaces;
using TaskManagementBackend.Domain.Entities;
using TaskManagementBackend.Domain.Enums;

namespace TaskManagementBackend.Infrastructure.Persistence.Seeding;

public class DatabaseSeeder
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly AdminSeedOptions _options;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(
        AppDbContext db,
        IPasswordHasher hasher,
        IOptions<AdminSeedOptions> options,
        ILogger<DatabaseSeeder> logger)
    {
        _db = db;
        _hasher = hasher;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await _db.Database.MigrateAsync(ct);

        var email = _options.Email.Trim().ToLowerInvariant();
        // IgnoreQueryFilters so the soft-delete filter does not hide a previously
        // deleted admin and let us seed a duplicate row.
        var exists = await _db.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Email == email, ct);
        if (exists)
        {
            _logger.LogInformation("Admin user already exists; skipping seed.");
            return;
        }

        var admin = new User
        {
            Id = Guid.NewGuid(),
            Name = _options.Name,
            Email = email,
            PasswordHash = _hasher.Hash(_options.Password),
            Role = UserRole.Admin,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(admin);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Seeded admin user {Email}", email);
    }
}
