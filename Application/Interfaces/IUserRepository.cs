using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Interfaces;

public interface IUserRepository
{
    Task<AppUser?> FindByPhoneAsync(string phone, CancellationToken cancellationToken = default);
    Task<AppUser?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<AppUser>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<AppUser>> GetForParentAsync(Guid parentId, CancellationToken cancellationToken = default);
    Task<int> CountActiveByRoleAsync(UserRole role, CancellationToken cancellationToken = default);
    Task<AppUser> AddAsync(AppUser user, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
