using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Interfaces;

public interface IUserAdministrationService
{
    Task<ServiceResult> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken);
    Task<ServiceResult> CreateChildAsync(Guid parentId, CreateStudentRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetChildResultsAsync(Guid parentId, Guid studentId, CancellationToken cancellationToken);
    Task<ServiceResult> GetOwnResultsAsync(Guid studentId, CancellationToken cancellationToken);

    Task<ServiceResult> GetManagedUsersAsync(UserRole actorRole, PageRequest page, string? search, CancellationToken cancellationToken);
    Task<ServiceResult> CreateManagedUserAsync(UserRole actorRole, CreateManagedUserRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> SetUserActiveAsync(UserRole actorRole, Guid userId, SetUserActiveRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> AssignStudentParentAsync(Guid studentId, SetStudentParentRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> ChangeUserRoleAsync(Guid userId, ChangeUserRoleRequest request, CancellationToken cancellationToken);

    Task<ServiceResult> GetStudentResultsAsync(Guid studentId, CancellationToken cancellationToken);
    Task<ServiceResult> AddStudentResultAsync(Guid adminId, Guid studentId, StudentResultRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> UpdateResultAsync(Guid resultId, StudentResultRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> DeleteResultAsync(Guid resultId, CancellationToken cancellationToken);

    Task<ServiceResult> UpdateOwnProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken);
}
