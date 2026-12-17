using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Services;

public sealed class AdminService(IUserRepository users, ICenterOwnerRepository centers)
{
    public async Task AssignCenterOwnerAsync(
        string centerId,
        Guid partnerId,
        CancellationToken cancellationToken = default)
    {
        var partner = await users.FindByIdAsync(partnerId, cancellationToken);
        if (partner is null || partner.Role != UserRole.Partner)
            throw new ArgumentException("Указанный пользователь не является партнёром");

        if (!await centers.AssignOwnerAsync(centerId, partnerId, cancellationToken))
            throw new KeyNotFoundException("Учебный центр не найден");
    }
}
