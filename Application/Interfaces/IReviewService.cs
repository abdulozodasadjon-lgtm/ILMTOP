using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;

namespace ILMTOP.Application.Interfaces;

public interface IReviewService
{
    Task<ServiceResult> GetForCenterAsync(string centerId, Guid? viewerId, CancellationToken cancellationToken);
    Task<ServiceResult> UpsertAsync(Guid authorId, string centerId, ReviewRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> DeleteOwnAsync(Guid authorId, string centerId, CancellationToken cancellationToken);
    Task<ServiceResult> DeleteAsAdminAsync(Guid reviewId, CancellationToken cancellationToken);
}
