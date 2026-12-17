namespace ILMTOP.Application.Interfaces;

public interface ICenterOwnerRepository
{
    Task<bool> AssignOwnerAsync(string centerId, Guid ownerId, CancellationToken cancellationToken = default);
}
