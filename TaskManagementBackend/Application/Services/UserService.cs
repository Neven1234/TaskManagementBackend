using TaskManagementBackend.Application.Common.Exceptions;
using TaskManagementBackend.Application.DTOs.Users;
using TaskManagementBackend.Application.Interfaces;
using TaskManagementBackend.Application.Interfaces.Repositories;
using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Application.Services;

public class UserService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;

    public UserService(IUserRepository users, IPasswordHasher hasher)
    {
        _users = users;
        _hasher = hasher;
    }

    public async Task<UserResponse> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException("User not found.");
        return Map(user);
    }

    public async Task<List<UserResponse>> GetAllAsync(CancellationToken ct)
    {
        var users = await _users.GetAllAsync(ct);
        return users.Select(Map).ToList();
    }

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await _users.EmailExistsAsync(email, ct))
            throw new ConflictException("A user with this email already exists.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = _hasher.Hash(request.Password),
            Role = request.Role,
            CreatedAt = DateTime.UtcNow
        };

        await _users.AddAsync(user, ct);
        await _users.SaveChangesAsync(ct);

        return Map(user);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var user = await _users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException("User not found.");

        // Soft delete via ISoftDeletable; the DbContext intercepts Remove() and flips the flag.
        _users.Remove(user);
        await _users.SaveChangesAsync(ct);
    }

    private static UserResponse Map(User u) => new()
    {
        Id = u.Id,
        Name = u.Name,
        Email = u.Email,
        Role = u.Role,
        CreatedAt = u.CreatedAt
    };
}
