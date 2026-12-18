using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

/// <summary>Проверки доступа к центру, общие для всех сервисов.</summary>
internal static class CenterAccess
{
    public static Task<bool> OwnsCenterAsync(this AppDbContext db, string centerId, Guid ownerId, CancellationToken cancellationToken) =>
        db.Centers.AnyAsync(center => center.Id == centerId && center.OwnerId == ownerId, cancellationToken);

    public static async Task<bool> HasCenterAccessAsync(this AppDbContext db, string centerId, Guid userId, CancellationToken cancellationToken) =>
        await db.OwnsCenterAsync(centerId, userId, cancellationToken) ||
        await db.CenterTeacherMemberships.AnyAsync(
            membership => membership.CenterId == centerId &&
                          membership.TeacherId == userId &&
                          membership.Status == CenterRequestStatus.Approved,
            cancellationToken);

    public static Task<bool> IsEnrolledAsync(this AppDbContext db, string centerId, Guid studentId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(student =>
                student.Id == studentId &&
                student.Role == UserRole.Student &&
                student.IsActive &&
                db.CenterStudentEnrollments.Any(enrollment =>
                    enrollment.CenterId == centerId &&
                    enrollment.StudentId == studentId &&
                    enrollment.Status == CenterRequestStatus.Approved),
            cancellationToken);
}
