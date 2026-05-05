using Microsoft.Extensions.Options;
using TaskManagementBackend.Application.Common.Exceptions;
using TaskManagementBackend.Application.DTOs.Auth;
using TaskManagementBackend.Application.Interfaces;
using TaskManagementBackend.Application.Interfaces.Repositories;
using TaskManagementBackend.Domain.Entities;
using TaskManagementBackend.Domain.Enums;
using TaskManagementBackend.Infrastructure.Auth;

namespace TaskManagementBackend.Application.Services;

public class AuthService
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenGenerator _jwt;
    private readonly JwtOptions _jwtOptions;

    public AuthService(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher hasher,
        IJwtTokenGenerator jwt,
        IOptions<JwtOptions> jwtOptions)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _hasher = hasher;
        _jwt = jwt;
        _jwtOptions = jwtOptions.Value;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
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
            Role = UserRole.User,
            CreatedAt = DateTime.UtcNow
        };

        await _users.AddAsync(user, ct);
        await _users.SaveChangesAsync(ct);

        return await IssueTokensAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _users.GetByEmailAsync(email, ct);
        if (user is null || !_hasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Invalid email or password.");

        return await IssueTokensAsync(user, ct);
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var existing = await _refreshTokens.GetByTokenAsync(refreshToken, ct)
            ?? throw new UnauthorizedException("Invalid refresh token.");

        if (!existing.IsActive)
            throw new UnauthorizedException("Refresh token is no longer valid.");

        var user = await _users.GetByIdAsync(existing.UserId, ct)
            ?? throw new UnauthorizedException("User no longer exists.");

        // Rotate: revoke the old token and issue a new one chained to it.
        var newRefresh = _jwt.GenerateRefreshToken();
        existing.RevokedAt = DateTime.UtcNow;
        existing.ReplacedByToken = newRefresh;

        var newRefreshEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            Token = newRefresh,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays),
            CreatedAt = DateTime.UtcNow
        };
        await _refreshTokens.AddAsync(newRefreshEntity, ct);
        await _refreshTokens.SaveChangesAsync(ct);

        var access = _jwt.GenerateAccessToken(user);
        return new AuthResponse
        {
            AccessToken = access.Token,
            AccessTokenExpiresAt = access.ExpiresAt,
            RefreshToken = newRefresh
        };
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
        var existing = await _refreshTokens.GetByTokenAsync(refreshToken, ct);
        if (existing is null || !existing.IsActive) return;

        existing.RevokedAt = DateTime.UtcNow;
        await _refreshTokens.SaveChangesAsync(ct);
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var access = _jwt.GenerateAccessToken(user);
        var refresh = _jwt.GenerateRefreshToken();

        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            Token = refresh,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays),
            CreatedAt = DateTime.UtcNow
        };
        await _refreshTokens.AddAsync(entity, ct);
        await _refreshTokens.SaveChangesAsync(ct);

        return new AuthResponse
        {
            AccessToken = access.Token,
            AccessTokenExpiresAt = access.ExpiresAt,
            RefreshToken = refresh
        };
    }
}
