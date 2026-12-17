using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;

namespace ILMTOP.Application.Interfaces;

public interface ICenterPortalService
{
    Task<ServiceResult> SubmitApplicationAsync(Guid applicantId, CenterApplicationRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetMyApplicationsAsync(Guid applicantId, CancellationToken cancellationToken);
    Task<ServiceResult> GetPendingApplicationsAsync(PageRequest page, CancellationToken cancellationToken);
    Task<ServiceResult> ReviewApplicationAsync(Guid reviewerId, Guid applicationId, ReviewCenterApplicationRequest request, CancellationToken cancellationToken);

    Task<ServiceResult> GetOwnedCentersAsync(Guid ownerId, CancellationToken cancellationToken);
    Task<ServiceResult> GetUnownedCentersAsync(CancellationToken cancellationToken);
    Task<ServiceResult> UpdateCenterProfileAsync(Guid ownerId, string centerId, UpdateCenterProfileRequest request, CancellationToken cancellationToken);

    Task<ServiceResult> GetTeachersAsync(Guid ownerId, string centerId, CancellationToken cancellationToken);
    Task<ServiceResult> CreateTeacherAsync(Guid ownerId, string centerId, CreateCenterTeacherRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> ReviewTeacherAsync(Guid ownerId, string centerId, Guid teacherId, ReviewCenterTeacherRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetTeacherCentersAsync(Guid teacherId, CancellationToken cancellationToken);
    Task<ServiceResult> RequestTeacherAccessAsync(Guid teacherId, TeacherCenterRequest request, CancellationToken cancellationToken);

    Task<ServiceResult> GetStudentsAsync(Guid actorId, string centerId, CancellationToken cancellationToken);
    Task<ServiceResult> RequestStudentAsync(Guid ownerId, string centerId, CenterStudentRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetEnrollmentRequestsForParentAsync(Guid parentId, CancellationToken cancellationToken);
    Task<ServiceResult> DecideEnrollmentAsync(Guid parentId, string centerId, Guid studentId, ParentCenterEnrollmentDecision request, CancellationToken cancellationToken);

    Task<ServiceResult> GetResultsAsync(Guid actorId, string centerId, Guid studentId, CancellationToken cancellationToken);
    Task<ServiceResult> AddResultAsync(Guid actorId, string centerId, Guid studentId, StudentResultRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> UpdateResultAsync(Guid actorId, string centerId, Guid resultId, StudentResultRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> DeleteResultAsync(Guid actorId, string centerId, Guid resultId, CancellationToken cancellationToken);
}
