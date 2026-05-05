using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Application.Interfaces;

public record TokenResult(string Token, DateTime ExpiresAt);

public interface IJwtTokenGenerator
{
    TokenResult GenerateAccessToken(User user);
    string GenerateRefreshToken();
}
