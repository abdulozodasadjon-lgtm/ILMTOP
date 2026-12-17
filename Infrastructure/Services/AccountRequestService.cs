using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

public sealed class AccountRequestService(AppDbContext db) : IAccountRequestService
{
    private const string LinkRequestSentMessage = "Если активный аккаунт родителя найден, запрос отправлен ему.";

    public async Task<ServiceResult> GetParentLinkStatusAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var student = await db.Users.AsNoTracking().SingleOrDefaultAsync(
            account => account.Id == studentId && account.Role == UserRole.Student,
            cancellationToken);
        if (student is null)
            return ServiceResult.Forbidden();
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
        return ServiceResult.Ok(new
        {
            linked = student.ParentId.HasValue,
            parentName = parent?.FullName,
            parentPhone = parent?.Phone,
            requestStatus = latestRequest
        });
    }

    public async Task<ServiceResult> RequestParentLinkAsync(
        Guid studentId,
        CreateStudentParentLinkRequest request,
        CancellationToken cancellationToken)
    {
        var student = await db.Users.SingleOrDefaultAsync(
            account => account.Id == studentId && account.Role == UserRole.Student && account.IsActive,
            cancellationToken);
        if (student is null)
            return ServiceResult.Forbidden();
        if (student.ParentId.HasValue)
            return ServiceResult.Conflict("Аккаунт уже связан с родителем");

        var parentPhone = PhoneNumber.TryNormalize(request.ParentPhone);
        var parentId = parentPhone is null
            ? null
            : await db.Users.Where(account =>
                    account.Phone == parentPhone &&
                    account.Role == UserRole.Parent &&
                    account.IsActive)
                .Select(account => (Guid?)account.Id)
                .SingleOrDefaultAsync(cancellationToken);
        if (!parentId.HasValue)
            return ServiceResult.Accepted("/api/student/parent-link-status", new { message = LinkRequestSentMessage });
        if (await db.StudentParentRequests.AnyAsync(
                item => item.StudentId == studentId && item.Status == CenterRequestStatus.Pending,
                cancellationToken))
            return ServiceResult.Conflict("Сначала дождитесь решения по предыдущему запросу");

        var linkRequest = await db.StudentParentRequests.SingleOrDefaultAsync(
            item => item.StudentId == studentId && item.ParentId == parentId.Value,
            cancellationToken);
        if (linkRequest is null)
        {
            db.StudentParentRequests.Add(new StudentParentRequest { StudentId = studentId, ParentId = parentId.Value });
        }
        else if (linkRequest.Status == CenterRequestStatus.Approved)
        {
            return ServiceResult.Conflict("Запрос уже подтверждён");
        }
        else
        {
            linkRequest.Status = CenterRequestStatus.Pending;
            linkRequest.CreatedAt = DateTimeOffset.UtcNow;
            linkRequest.ReviewedAt = null;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Accepted("/api/student/parent-link-status", new { message = LinkRequestSentMessage });
    }

    public async Task<ServiceResult> GetPendingStudentLinksAsync(Guid parentId, CancellationToken cancellationToken)
    {
        var requests = await db.StudentParentRequests.AsNoTracking()
            .Where(request => request.ParentId == parentId && request.Status == CenterRequestStatus.Pending)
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
        return ServiceResult.Ok(requests);
    }

    public async Task<ServiceResult> ReviewStudentLinkAsync(
        Guid parentId,
        Guid studentId,
        ParentReviewStudentLinkRequest request,
        CancellationToken cancellationToken)
    {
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
            return ServiceResult.NotFound();

        if (request.Approve)
            student.LinkToParent(parentId);
        linkRequest.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
        linkRequest.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult> GetAdminApplicationAsync(Guid applicantId, CancellationToken cancellationToken)
    {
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
        return ServiceResult.Ok(application);
    }

    public async Task<ServiceResult> SubmitAdminApplicationAsync(
        Guid applicantId,
        AdminRoleApplicationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Note?.Length > 1000)
            return ServiceResult.BadRequest("Комментарий не должен превышать 1000 символов");
        if (await db.AdminRoleApplications.AnyAsync(
                item => item.ApplicantId == applicantId && item.Status == CenterRequestStatus.Pending,
                cancellationToken))
            return ServiceResult.Conflict("Заявка уже ожидает проверки");

        db.AdminRoleApplications.Add(new AdminRoleApplication
        {
            ApplicantId = applicantId,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
        });
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Accepted("/api/account/admin-application", new { status = CenterRequestStatus.Pending.ToString() });
    }

    public async Task<ServiceResult> GetPendingAdminApplicationsAsync(PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.AdminRoleApplications.AsNoTracking()
            .Where(item => item.Status == CenterRequestStatus.Pending);
        var total = await query.CountAsync(cancellationToken);
        var applications = await query
            .OrderBy(item => item.CreatedAt)
            .Skip(page.Skip)
            .Take(page.PageSize)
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
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(new PagedValue(applications, total));
    }

    public async Task<ServiceResult> ReviewAdminApplicationAsync(
        Guid reviewerId,
        Guid applicationId,
        ReviewAdminRoleApplicationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ReviewNote?.Length > 1000)
            return ServiceResult.BadRequest("Комментарий не должен превышать 1000 символов");

        var application = await db.AdminRoleApplications.SingleOrDefaultAsync(item => item.Id == applicationId, cancellationToken);
        if (application is null)
            return ServiceResult.NotFound();
        if (application.Status != CenterRequestStatus.Pending)
            return ServiceResult.Conflict("Заявка уже рассмотрена");
        var applicant = await db.Users.SingleOrDefaultAsync(
            account => account.Id == application.ApplicantId && account.IsActive,
            cancellationToken);
        if (applicant is null || applicant.Role is UserRole.Admin or UserRole.SuperAdmin)
            return ServiceResult.Conflict("Аккаунт заявителя больше не подходит для повышения");
        if (request.Approve &&
            applicant.Role == UserRole.Partner &&
            await db.Centers.AnyAsync(center => center.OwnerId == applicant.Id, cancellationToken))
            return ServiceResult.Conflict("Перед повышением передайте центры другому владельцу");

        if (request.Approve)
            applicant.ChangeRole(UserRole.Admin);
        application.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
        application.ReviewNote = string.IsNullOrWhiteSpace(request.ReviewNote) ? null : request.ReviewNote.Trim();
        application.ReviewedById = reviewerId;
        application.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok(new { application.Id, status = application.Status.ToString() });
    }
}
