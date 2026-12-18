using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;

namespace ILMTOP.Application.Interfaces;

public interface IAccountRequestService
{
    Task<ServiceResult> GetParentLinkStatusAsync(Guid studentId, CancellationToken cancellationToken);
    Task<ServiceResult> RequestParentLinkAsync(Guid studentId, CreateStudentParentLinkRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetPendingStudentLinksAsync(Guid parentId, CancellationToken cancellationToken);
    Task<ServiceResult> ReviewStudentLinkAsync(Guid parentId, Guid studentId, ParentReviewStudentLinkRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetAdminApplicationAsync(Guid applicantId, CancellationToken cancellationToken);
    Task<ServiceResult> SubmitAdminApplicationAsync(Guid applicantId, AdminRoleApplicationRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetPendingAdminApplicationsAsync(PageRequest page, CancellationToken cancellationToken);
    Task<ServiceResult> ReviewAdminApplicationAsync(Guid reviewerId, Guid applicationId, ReviewAdminRoleApplicationRequest request, CancellationToken cancellationToken);
}
