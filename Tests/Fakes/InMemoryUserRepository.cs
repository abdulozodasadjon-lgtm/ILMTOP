using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;

namespace ILMTOP.Tests.Fakes;

internal sealed class InMemoryUserRepository : IUserRepository
{
    public List<AppUser> Users { get; } = [];

    public Task<AppUser?> FindByPhoneAsync(string phone, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.SingleOrDefault(user => user.Phone == phone));

    public Task<AppUser?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.SingleOrDefault(user => user.Id == id));

    public Task<IReadOnlyCollection<AppUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<AppUser>>(Users.ToArray());

    public Task<IReadOnlyCollection<AppUser>> GetForParentAsync(Guid parentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<AppUser>>(Users.Where(user => user.ParentId == parentId).ToArray());

    public Task<int> CountActiveByRoleAsync(UserRole role, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.Count(user => user.Role == role && user.IsActive));

    public Task<AppUser> AddAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        Users.Add(user);
        return Task.FromResult(user);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
