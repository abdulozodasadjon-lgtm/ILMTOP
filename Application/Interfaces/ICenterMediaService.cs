using ILMTOP.Application.Common;

namespace ILMTOP.Application.Interfaces;

public interface ICenterMediaService
{
    Task<ServiceResult> SavePhotoAsync(Guid ownerId, string centerId, Stream content, long length, CancellationToken cancellationToken);
    Task<ServiceResult> DeletePhotoAsync(Guid ownerId, string centerId, CancellationToken cancellationToken);
}
