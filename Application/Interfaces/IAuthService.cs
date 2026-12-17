using ILMTOP.Application.DTOs;
using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AppUser> CreatePartnerAsync(PartnerCreateRequest request, CancellationToken cancellationToken = default);
    Task<AppUser> CreateChildAsync(CreateStudentRequest request, Guid parentId, CancellationToken cancellationToken = default);
    Task<AppUser> CreateCenterTeacherAsync(CreateCenterTeacherRequest request, string centerId, Guid ownerId, CancellationToken cancellationToken = default);
    Task<AppUser> CreateManagedUserAsync(CreateManagedUserRequest request, UserRole actorRole, CancellationToken cancellationToken = default);
    Task ChangeUserRoleAsync(Guid userId, UserRole role, Guid? parentId, CancellationToken cancellationToken = default);
    Task AssignStudentParentAsync(Guid studentId, Guid? parentId, CancellationToken cancellationToken = default);
    Task SetUserActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default);
    Task EnsureBootstrapAdminAsync(string fullName, string phone, string password, UserRole role, CancellationToken cancellationToken = default);
    string CreateAccessToken(AppUser user);
    Task EnsureAdminAsync(string fullName, string phone, string password, CancellationToken cancellationToken = default);
}
