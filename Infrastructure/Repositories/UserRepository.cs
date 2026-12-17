using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Repositories;

public sealed class UserRepository(AppDbContext dbContext) : IUserRepository
{
    public Task<AppUser?> FindByPhoneAsync(string phone, CancellationToken cancellationToken = default) =>
        dbContext.Users.SingleOrDefaultAsync(x => x.Phone == phone, cancellationToken);

    public Task<AppUser?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyCollection<AppUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Users.AsNoTracking().OrderBy(x => x.FullName).ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<AppUser>> GetForParentAsync(
        Guid parentId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Users.AsNoTracking()
            .Where(x => x.ParentId == parentId && x.Role == UserRole.Student)
            .OrderBy(x => x.FullName)
            .ToArrayAsync(cancellationToken);

    public Task<int> CountActiveByRoleAsync(UserRole role, CancellationToken cancellationToken = default) =>
        dbContext.Users.CountAsync(x => x.Role == role && x.IsActive, cancellationToken);

    public async Task<AppUser> AddAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        return user;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
