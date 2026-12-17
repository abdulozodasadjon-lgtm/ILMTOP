using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ILMTOP.Application.DTOs;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public static class AccountRequestEndpoints
{
    public static void MapAccountRequestEndpoints(this WebApplication app)
    {
        app.MapGet("/api/student/parent-link-status", async (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var studentId))
                return Results.Unauthorized();
            var student = await db.Users.AsNoTracking().SingleOrDefaultAsync(
                account => account.Id == studentId && account.Role == UserRole.Student,
                cancellationToken);
            if (student is null)
                return Results.Forbid();
            var parent = student.ParentId.HasValue
                ? await db.Users.Where(account => account.Id == student.ParentId.Value)
                    .Select(account => new { account.FullName, account.Phone })
                    .SingleOrDefaultAsync(cancellationToken)
                : null;
            var latestRequest = await db.StudentParentRequests.AsNoTracking()
                .Where(request => request.StudentId == studentId)
                .OrderByDescending(request => request.CreatedAt)
                .Select(request => request.Status.ToString())
                .FirstOrDefaultAsync(cancellationToken);
            return Results.Ok(new
            {
                linked = student.ParentId.HasValue,
                parentName = parent?.FullName,
                parentPhone = parent?.Phone,
                requestStatus = latestRequest
            });
        }).RequireAuthorization(policy => policy.RequireRole("Student"));

        app.MapPost("/api/student/parent-link-requests", async (
            CreateStudentParentLinkRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var studentId))
                return Results.Unauthorized();
            var student = await db.Users.SingleOrDefaultAsync(
                account => account.Id == studentId && account.Role == UserRole.Student && account.IsActive,
                cancellationToken);
            if (student is null)
                return Results.Forbid();
            if (student.ParentId.HasValue)
                return Results.Conflict(new { message = "Аккаунт уже связан с родителем" });

            var parentPhone = NormalizePhone(request.ParentPhone);
            var parentId = parentPhone is null
                ? null
                : await db.Users.Where(account =>
                        account.Phone == parentPhone &&
                        account.Role == UserRole.Parent &&
                        account.IsActive)
                    .Select(account => (Guid?)account.Id)
                    .SingleOrDefaultAsync(cancellationToken);
            if (!parentId.HasValue)
                return Results.Accepted("/api/student/parent-link-status", new
                {
                    message = "Если активный аккаунт родителя найден, запрос отправлен ему."
                });
            if (await db.StudentParentRequests.AnyAsync(
                    item => item.StudentId == studentId && item.Status == CenterRequestStatus.Pending,
                    cancellationToken))
                return Results.Conflict(new { message = "Сначала дождитесь решения по предыдущему запросу" });

            var linkRequest = await db.StudentParentRequests.SingleOrDefaultAsync(
                item => item.StudentId == studentId && item.ParentId == parentId.Value,
                cancellationToken);
            if (linkRequest is null)
            {
                db.StudentParentRequests.Add(new StudentParentRequest
                {
                    StudentId = studentId,
                    ParentId = parentId.Value
                });
            }
            else if (linkRequest.Status == CenterRequestStatus.Pending)
            {
                return Results.Conflict(new { message = "Запрос уже ожидает подтверждения родителя" });
            }
            else if (linkRequest.Status == CenterRequestStatus.Approved)
            {
                return Results.Conflict(new { message = "Запрос уже подтверждён" });
            }
            else
            {
                linkRequest.Status = CenterRequestStatus.Pending;
                linkRequest.CreatedAt = DateTimeOffset.UtcNow;
                linkRequest.ReviewedAt = null;
            }

            await db.SaveChangesAsync(cancellationToken);
            return Results.Accepted("/api/student/parent-link-status", new
            {
                message = "Если активный аккаунт родителя найден, запрос отправлен ему."
            });
        }).RequireAuthorization(policy => policy.RequireRole("Student"));

        app.MapGet("/api/parent/student-link-requests", async (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var parentId))
                return Results.Unauthorized();
            var requests = await db.StudentParentRequests.AsNoTracking()
                .Where(request => request.ParentId == parentId &&
                                 request.Status == CenterRequestStatus.Pending)
                .Join(db.Users.AsNoTracking().Where(student =>
                        student.Role == UserRole.Student &&
                        student.IsActive &&
                        student.ParentId == null),
                    request => request.StudentId,
                    student => student.Id,
                    (request, student) => new
                    {
                        studentId = student.Id,
                        student.FullName,
                        student.Phone,
                        request.CreatedAt
                    })
                .OrderBy(request => request.CreatedAt)
                .ToArrayAsync(cancellationToken);
            return Results.Ok(requests);
        }).RequireAuthorization(policy => policy.RequireRole("Parent"));

        app.MapPatch("/api/parent/student-link-requests/{studentId:guid}", async (
            Guid studentId,
            ParentReviewStudentLinkRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var parentId))
                return Results.Unauthorized();
            var linkRequest = await db.StudentParentRequests.SingleOrDefaultAsync(
                item => item.StudentId == studentId &&
                        item.ParentId == parentId &&
                        item.Status == CenterRequestStatus.Pending,
                cancellationToken);
            var student = await db.Users.SingleOrDefaultAsync(
                account => account.Id == studentId &&
                           account.Role == UserRole.Student &&
                           account.IsActive &&
                           account.ParentId == null,
                cancellationToken);
            if (linkRequest is null || student is null)
                return Results.NotFound();

            if (request.Approve)
                student.LinkToParent(parentId);
            linkRequest.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
            linkRequest.ReviewedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole("Parent"));

        app.MapGet("/api/account/admin-application", async (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var applicantId))
                return Results.Unauthorized();
            var application = await db.AdminRoleApplications.AsNoTracking()
                .Where(item => item.ApplicantId == applicantId)
                .OrderByDescending(item => item.CreatedAt)
                .Select(item => new
                {
                    status = item.Status.ToString(),
                    item.Note,
                    item.ReviewNote,
                    item.CreatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
            return Results.Ok(application);
        }).RequireAuthorization(policy => policy.RequireRole("Parent", "Student", "Teacher", "Partner"));

        app.MapPost("/api/account/admin-application", async (
            AdminRoleApplicationRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var applicantId))
                return Results.Unauthorized();
            if (request.Note?.Length > 1000)
                return Results.BadRequest(new { message = "Комментарий не должен превышать 1000 символов" });
            if (await db.AdminRoleApplications.AnyAsync(
                    item => item.ApplicantId == applicantId &&
                            item.Status == CenterRequestStatus.Pending,
                    cancellationToken))
                return Results.Conflict(new { message = "Заявка уже ожидает проверки" });

            db.AdminRoleApplications.Add(new AdminRoleApplication
            {
                ApplicantId = applicantId,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
            });
            await db.SaveChangesAsync(cancellationToken);
            return Results.Accepted("/api/account/admin-application", new { status = CenterRequestStatus.Pending.ToString() });
        }).RequireAuthorization(policy => policy.RequireRole("Parent", "Student", "Teacher", "Partner"));

        app.MapGet("/api/superadmin/admin-applications", async (
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var applications = await db.AdminRoleApplications.AsNoTracking()
                .Where(item => item.Status == CenterRequestStatus.Pending)
                .Join(db.Users.AsNoTracking(),
                    item => item.ApplicantId,
                    applicant => applicant.Id,
                    (item, applicant) => new
                    {
                        item.Id,
                        applicantId = applicant.Id,
                        applicant.FullName,
                        applicant.Phone,
                        role = applicant.Role.ToString(),
                        item.Note,
                        item.CreatedAt
                    })
                .OrderBy(item => item.CreatedAt)
                .ToArrayAsync(cancellationToken);
            return Results.Ok(applications);
        }).RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));

        app.MapPatch("/api/superadmin/admin-applications/{applicationId:guid}", async (
            Guid applicationId,
            ReviewAdminRoleApplicationRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var reviewerId))
                return Results.Unauthorized();
            if (request.ReviewNote?.Length > 1000)
                return Results.BadRequest(new { message = "Комментарий не должен превышать 1000 символов" });

            var application = await db.AdminRoleApplications.SingleOrDefaultAsync(
                item => item.Id == applicationId,
                cancellationToken);
            if (application is null)
                return Results.NotFound();
            if (application.Status != CenterRequestStatus.Pending)
                return Results.Conflict(new { message = "Заявка уже рассмотрена" });
            var applicant = await db.Users.SingleOrDefaultAsync(
                account => account.Id == application.ApplicantId && account.IsActive,
                cancellationToken);
            if (applicant is null || applicant.Role is UserRole.Admin or UserRole.SuperAdmin)
                return Results.Conflict(new { message = "Аккаунт заявителя больше не подходит для повышения" });
            if (request.Approve &&
                applicant.Role == UserRole.Partner &&
                await db.Centers.AnyAsync(center => center.OwnerId == applicant.Id, cancellationToken))
                return Results.Conflict(new { message = "Перед повышением передайте центры другому владельцу" });

            if (request.Approve)
                applicant.ChangeRole(UserRole.Admin);
            application.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
            application.ReviewNote = string.IsNullOrWhiteSpace(request.ReviewNote) ? null : request.ReviewNote.Trim();
            application.ReviewedById = reviewerId;
            application.ReviewedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(new { application.Id, status = application.Status.ToString() });
        }).RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));
    }

    private static bool TryGetUserId(ClaimsPrincipal user, out Guid userId) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length == 9)
            digits = "992" + digits;
        return digits.Length == 12 && digits.StartsWith("992", StringComparison.Ordinal)
            ? "+" + digits
            : null;
    }
}
