using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Application.Interfaces.Repositories;

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default);
    Task AddAsync(RefreshToken token, CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
