using ILMTOP.Application.Interfaces;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Repositories;

public sealed class CenterOwnerRepository(AppDbContext dbContext) : ICenterOwnerRepository
{
    public async Task<bool> AssignOwnerAsync(string centerId, Guid ownerId, CancellationToken cancellationToken = default)
    {
        var center = await dbContext.Centers.SingleOrDefaultAsync(x => x.Id == centerId, cancellationToken);
        if (center is null)
            return false;

        center.OwnerId = ownerId;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
