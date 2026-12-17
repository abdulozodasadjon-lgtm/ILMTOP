using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

public sealed class CenterPortalService(AppDbContext db, IAuthService authService) : ICenterPortalService
{
    private const double DushanbeLat = 38.5598;
    private const double DushanbeLng = 68.7870;

    // ---------- Заявки на подключение центра ----------

    public async Task<ServiceResult> SubmitApplicationAsync(Guid applicantId, CenterApplicationRequest request, CancellationToken cancellationToken)
    {
        if (await db.CenterApplications.AnyAsync(
                application => application.ApplicantId == applicantId &&
                               application.Status == CenterRequestStatus.Pending,
                cancellationToken))
            return ServiceResult.Conflict("У вас уже есть заявка, ожидающая проверки");

        var applicantExists = await db.Users.AnyAsync(
            account => account.Id == applicantId &&
                       (account.Role == UserRole.Parent || account.Role == UserRole.Partner) &&
                       account.IsActive,
            cancellationToken);
        if (!applicantExists)
            return ServiceResult.Forbidden();

        CenterApplication application;
        if (!string.IsNullOrWhiteSpace(request.CenterId))
        {
            var center = await db.Centers.SingleOrDefaultAsync(item => item.Id == request.CenterId, cancellationToken);
            if (center is null)
                return ServiceResult.NotFound("Учебный центр не найден");
            if (center.OwnerId.HasValue)
                return ServiceResult.Conflict("У этого центра уже есть владелец");
            application = new CenterApplication { ApplicantId = applicantId, ExistingCenterId = center.Id };
        }
        else
        {
            var validationError = ValidateCenterApplication(request);
            if (validationError is not null)
                return ServiceResult.BadRequest(validationError);

            var requestedCategory = request.Category!.Trim();
            var categoryName = await db.Categories
                .Where(category => category.NameRu == requestedCategory || category.Slug == requestedCategory)
                .Select(category => category.NameRu)
                .SingleOrDefaultAsync(cancellationToken);
            if (categoryName is null)
                return ServiceResult.BadRequest("Выберите категорию из каталога");

            application = new CenterApplication
            {
                ApplicantId = applicantId,
                ProposedName = request.Name!.Trim(),
                // Храним каноническое название категории, чтобы центр находился фильтром каталога.
                ProposedCategory = categoryName,
                ProposedDistrict = request.District!.Trim(),
                ProposedAddress = request.Address!.Trim(),
                ProposedLandmark = string.IsNullOrWhiteSpace(request.Landmark) ? null : request.Landmark.Trim(),
                ProposedAge = string.IsNullOrWhiteSpace(request.Age) ? null : request.Age.Trim(),
                ProposedPhone = PhoneNumber.TryNormalize(request.Phone),
                ProposedLat = request.Lat ?? DushanbeLat,
                ProposedLng = request.Lng ?? DushanbeLng
            };
        }

        db.CenterApplications.Add(application);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Created($"/api/center-applications/{application.Id}", new
        {
            application.Id,
            status = application.Status.ToString(),
            application.CreatedAt
        });
    }

    public async Task<ServiceResult> GetMyApplicationsAsync(Guid applicantId, CancellationToken cancellationToken)
    {
        var applications = await db.CenterApplications.AsNoTracking()
            .Where(application => application.ApplicantId == applicantId)
            .OrderByDescending(application => application.CreatedAt)
            .Select(application => new
            {
                application.Id,
                application.ExistingCenterId,
                centerName = application.ExistingCenterId == null
                    ? application.ProposedName
                    : db.Centers.Where(center => center.Id == application.ExistingCenterId)
                        .Select(center => center.Name).FirstOrDefault(),
                status = application.Status.ToString(),
                application.ReviewNote,
                application.CreatedAt
            })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(applications);
    }

    public async Task<ServiceResult> GetPendingApplicationsAsync(PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.CenterApplications.AsNoTracking()
            .Where(application => application.Status == CenterRequestStatus.Pending);
        var total = await query.CountAsync(cancellationToken);
        var applications = await query
            .OrderBy(application => application.CreatedAt)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Join(db.Users.AsNoTracking(),
                application => application.ApplicantId,
                applicant => applicant.Id,
                (application, applicant) => new
                {
                    application.Id,
                    applicantId = applicant.Id,
                    applicant.FullName,
                    applicant.Phone,
                    application.ExistingCenterId,
                    centerName = application.ExistingCenterId == null
                        ? application.ProposedName
                        : db.Centers.Where(center => center.Id == application.ExistingCenterId)
                            .Select(center => center.Name).FirstOrDefault(),
                    category = application.ExistingCenterId == null
                        ? application.ProposedCategory
                        : db.Centers.Where(center => center.Id == application.ExistingCenterId)
                            .Select(center => center.Category).FirstOrDefault(),
                    district = application.ExistingCenterId == null
                        ? application.ProposedDistrict
                        : db.Centers.Where(center => center.Id == application.ExistingCenterId)
                            .Select(center => center.District).FirstOrDefault(),
                    address = application.ExistingCenterId == null
                        ? application.ProposedAddress
                        : db.Centers.Where(center => center.Id == application.ExistingCenterId)
                            .Select(center => center.Address).FirstOrDefault(),
                    application.CreatedAt
                })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(new PagedValue(applications, total));
    }

    public async Task<ServiceResult> ReviewApplicationAsync(
        Guid reviewerId,
        Guid applicationId,
        ReviewCenterApplicationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ReviewNote?.Length > 1000)
            return ServiceResult.BadRequest("Комментарий не должен превышать 1000 символов");

        var application = await db.CenterApplications.SingleOrDefaultAsync(item => item.Id == applicationId, cancellationToken);
        if (application is null)
            return ServiceResult.NotFound();
        if (application.Status != CenterRequestStatus.Pending)
            return ServiceResult.Conflict("Заявка уже рассмотрена");

        var applicant = await db.Users.SingleOrDefaultAsync(
            account => account.Id == application.ApplicantId &&
                       (account.Role == UserRole.Parent || account.Role == UserRole.Partner) &&
                       account.IsActive,
            cancellationToken);
        if (applicant is null)
            return ServiceResult.Conflict("Аккаунт заявителя недоступен");

        if (request.Approve)
        {
            EducationCenter center;
            if (application.ExistingCenterId is not null)
            {
                var existing = await db.Centers.SingleOrDefaultAsync(item => item.Id == application.ExistingCenterId, cancellationToken);
                if (existing is null)
                    return ServiceResult.Conflict("Выбранный центр больше не существует");
                if (existing.OwnerId.HasValue)
                    return ServiceResult.Conflict("Центр уже подключён другим владельцем");
                center = existing;
            }
            else
            {
                var (ageMin, ageMax) = AgeRange.Parse(application.ProposedAge);
                center = new EducationCenter
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = application.ProposedName!,
                    Category = application.ProposedCategory!,
                    District = application.ProposedDistrict!,
                    Address = application.ProposedAddress!,
                    Landmark = application.ProposedLandmark ?? string.Empty,
                    Age = application.ProposedAge ?? $"{ageMin}–{ageMax} лет",
                    AgeMin = ageMin,
                    AgeMax = ageMax,
                    Image = string.Empty,
                    Lat = application.ProposedLat,
                    Lng = application.ProposedLng,
                    Verified = false,
                    Phone = application.ProposedPhone
                };
                db.Centers.Add(center);
            }

            center.OwnerId = applicant.Id;
            applicant.ChangeRole(UserRole.Partner);
        }

        application.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
        application.ReviewNote = string.IsNullOrWhiteSpace(request.ReviewNote) ? null : request.ReviewNote.Trim();
        application.ReviewedById = reviewerId;
        application.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok(new { application.Id, status = application.Status.ToString() });
    }

    // ---------- Центры владельца ----------

    public async Task<ServiceResult> GetOwnedCentersAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var centers = await db.Centers.AsNoTracking()
            .Where(center => center.OwnerId == ownerId)
            .OrderBy(center => center.Name)
            .Select(center => new
            {
                center.Id,
                center.Name,
                center.Category,
                center.District,
                center.Address,
                center.Verified,
                center.Phone,
                center.Description,
                center.MinPrice,
                center.Image,
                center.TelegramChatId,
                center.Rating,
                center.Reviews
            })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(centers);
    }

    public async Task<ServiceResult> GetUnownedCentersAsync(CancellationToken cancellationToken)
    {
        var centers = await db.Centers.AsNoTracking()
            .Where(center => center.OwnerId == null)
            .OrderBy(center => center.Name)
            .Select(center => new { center.Id, center.Name, center.District })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(centers);
    }

    public async Task<ServiceResult> UpdateCenterProfileAsync(
        Guid ownerId,
        string centerId,
        UpdateCenterProfileRequest request,
        CancellationToken cancellationToken)
    {
        var center = await db.Centers.SingleOrDefaultAsync(item => item.Id == centerId && item.OwnerId == ownerId, cancellationToken);
        if (center is null)
            return ServiceResult.NotFound();

        string? phone = null;
        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            phone = PhoneNumber.TryNormalize(request.Phone);
            if (phone is null)
                return ServiceResult.BadRequest(PhoneNumber.FormatHint);
        }
        if (request.Description?.Trim().Length > 2000)
            return ServiceResult.BadRequest("Описание не должно превышать 2000 символов");
        if (request.MinPrice is < 0 or > 100_000)
            return ServiceResult.BadRequest("Укажите цену от 0 до 100 000 сомони");
        var chatId = request.TelegramChatId?.Trim();
        if (!string.IsNullOrEmpty(chatId) && !IsTelegramChatId(chatId))
            return ServiceResult.BadRequest("Telegram chat id — это число (например, 123456789 или -1001234567890)");

        center.Phone = phone;
        center.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (request.MinPrice.HasValue)
            center.MinPrice = request.MinPrice.Value;
        center.TelegramChatId = string.IsNullOrEmpty(chatId) ? null : chatId;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok(new
        {
            center.Id,
            center.Phone,
            center.Description,
            center.MinPrice,
            center.TelegramChatId
        });
    }

    // ---------- Учителя ----------

    public async Task<ServiceResult> GetTeachersAsync(Guid ownerId, string centerId, CancellationToken cancellationToken)
    {
        if (!await db.OwnsCenterAsync(centerId, ownerId, cancellationToken))
            return ServiceResult.NotFound();

        var teachers = await db.CenterTeacherMemberships.AsNoTracking()
            .Where(membership => membership.CenterId == centerId)
            .Join(db.Users.AsNoTracking(),
                membership => membership.TeacherId,
                teacher => teacher.Id,
                (membership, teacher) => new
                {
                    id = teacher.Id,
                    teacher.FullName,
                    teacher.Phone,
                    status = membership.Status.ToString(),
                    membership.RequestedAt
                })
            .OrderBy(teacher => teacher.FullName)
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(teachers);
    }

    public async Task<ServiceResult> CreateTeacherAsync(
        Guid ownerId,
        string centerId,
        CreateCenterTeacherRequest request,
        CancellationToken cancellationToken)
    {
        if (!await db.OwnsCenterAsync(centerId, ownerId, cancellationToken))
            return ServiceResult.NotFound();

        try
        {
            var teacher = await authService.CreateCenterTeacherAsync(request, centerId, ownerId, cancellationToken);
            return ServiceResult.Created($"/api/center/{centerId}/teachers/{teacher.Id}", new
            {
                teacher.Id,
                teacher.FullName,
                teacher.Phone,
                status = CenterRequestStatus.Approved.ToString()
            });
        }
        catch (ArgumentException exception)
        {
            return ServiceResult.BadRequest(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceResult.Conflict(exception.Message);
        }
    }

    public async Task<ServiceResult> ReviewTeacherAsync(
        Guid ownerId,
        string centerId,
        Guid teacherId,
        ReviewCenterTeacherRequest request,
        CancellationToken cancellationToken)
    {
        if (!await db.OwnsCenterAsync(centerId, ownerId, cancellationToken))
            return ServiceResult.NotFound();
        var membership = await db.CenterTeacherMemberships.SingleOrDefaultAsync(
            item => item.CenterId == centerId && item.TeacherId == teacherId,
            cancellationToken);
        if (membership is null || membership.Status != CenterRequestStatus.Pending)
            return ServiceResult.NotFound();

        membership.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
        membership.ReviewedById = ownerId;
        membership.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult> GetTeacherCentersAsync(Guid teacherId, CancellationToken cancellationToken)
    {
        var centers = await db.CenterTeacherMemberships.AsNoTracking()
            .Where(membership => membership.TeacherId == teacherId)
            .Join(db.Centers.AsNoTracking(),
                membership => membership.CenterId,
                center => center.Id,
                (membership, center) => new
                {
                    center.Id,
                    center.Name,
                    center.Category,
                    center.District,
                    status = membership.Status.ToString()
                })
            .OrderBy(center => center.Name)
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(centers);
    }

    public async Task<ServiceResult> RequestTeacherAccessAsync(Guid teacherId, TeacherCenterRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Centers.AnyAsync(center => center.Id == request.CenterId, cancellationToken))
            return ServiceResult.NotFound("Учебный центр не найден");

        var membership = await db.CenterTeacherMemberships.SingleOrDefaultAsync(
            item => item.CenterId == request.CenterId && item.TeacherId == teacherId,
            cancellationToken);
        if (membership is null)
        {
            membership = new CenterTeacherMembership { CenterId = request.CenterId, TeacherId = teacherId };
            db.CenterTeacherMemberships.Add(membership);
        }
        else if (membership.Status == CenterRequestStatus.Approved)
        {
            return ServiceResult.Conflict("Вы уже подключены к этому центру");
        }
        else if (membership.Status == CenterRequestStatus.Pending)
        {
            return ServiceResult.Conflict("Запрос уже ожидает подтверждения центра");
        }
        else
        {
            membership.Status = CenterRequestStatus.Pending;
            membership.ReviewedAt = null;
            membership.ReviewedById = null;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Accepted("/api/teacher/centers", new { status = membership.Status.ToString() });
    }

    // ---------- Ученики ----------

    public async Task<ServiceResult> GetStudentsAsync(Guid actorId, string centerId, CancellationToken cancellationToken)
    {
        if (!await db.HasCenterAccessAsync(centerId, actorId, cancellationToken))
            return ServiceResult.NotFound();
        var students = await db.CenterStudentEnrollments.AsNoTracking()
            .Where(enrollment => enrollment.CenterId == centerId &&
                                 enrollment.Status == CenterRequestStatus.Approved)
            .Join(db.Users.AsNoTracking(),
                enrollment => enrollment.StudentId,
                student => student.Id,
                (enrollment, student) => new
                {
                    student.Role,
                    student.IsActive,
                    id = student.Id,
                    student.FullName,
                    student.Phone
                })
            .Where(student => student.Role == UserRole.Student && student.IsActive)
            .OrderBy(student => student.FullName)
            .Select(student => new { student.id, student.FullName, student.Phone })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(students);
    }

    public async Task<ServiceResult> RequestStudentAsync(
        Guid ownerId,
        string centerId,
        CenterStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (!await db.OwnsCenterAsync(centerId, ownerId, cancellationToken))
            return ServiceResult.NotFound();

        var phone = PhoneNumber.TryNormalize(request.Phone);
        if (phone is not null)
        {
            var student = await db.Users.SingleOrDefaultAsync(
                account => account.Phone == phone &&
                           account.Role == UserRole.Student &&
                           account.IsActive &&
                           account.ParentId != null,
                cancellationToken);
            if (student is not null)
            {
                var enrollment = await db.CenterStudentEnrollments.SingleOrDefaultAsync(
                    item => item.CenterId == centerId && item.StudentId == student.Id,
                    cancellationToken);
                if (enrollment is null)
                {
                    db.CenterStudentEnrollments.Add(new CenterStudentEnrollment { CenterId = centerId, StudentId = student.Id });
                    await db.SaveChangesAsync(cancellationToken);
                }
                else if (enrollment.Status == CenterRequestStatus.Rejected)
                {
                    enrollment.Status = CenterRequestStatus.Pending;
                    enrollment.ReviewedAt = null;
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
        }

        // Одинаковый ответ независимо от того, найден ли ученик: номера телефонов нельзя перебирать.
        return ServiceResult.Accepted($"/api/center/{centerId}/students", new
        {
            message = "Если аккаунт ученика связан с родителем, запрос отправлен родителю на подтверждение."
        });
    }

    public async Task<ServiceResult> GetEnrollmentRequestsForParentAsync(Guid parentId, CancellationToken cancellationToken)
    {
        var requests = await db.CenterStudentEnrollments.AsNoTracking()
            .Where(enrollment => enrollment.Status != CenterRequestStatus.Rejected)
            .Join(db.Users.AsNoTracking().Where(student =>
                    student.ParentId == parentId &&
                    student.Role == UserRole.Student &&
                    student.IsActive),
                enrollment => enrollment.StudentId,
                student => student.Id,
                (enrollment, student) => new
                {
                    enrollment.CenterId,
                    studentId = student.Id,
                    studentName = student.FullName,
                    centerName = db.Centers.Where(center => center.Id == enrollment.CenterId)
                        .Select(center => center.Name).FirstOrDefault(),
                    status = enrollment.Status.ToString(),
                    enrollment.RequestedAt
                })
            .OrderBy(request => request.RequestedAt)
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(requests);
    }

    public async Task<ServiceResult> DecideEnrollmentAsync(
        Guid parentId,
        string centerId,
        Guid studentId,
        ParentCenterEnrollmentDecision request,
        CancellationToken cancellationToken)
    {
        var enrollment = await db.CenterStudentEnrollments.SingleOrDefaultAsync(
            item => item.CenterId == centerId && item.StudentId == studentId,
            cancellationToken);
        var belongsToParent = await db.Users.AnyAsync(
            student => student.Id == studentId &&
                       student.Role == UserRole.Student &&
                       student.ParentId == parentId,
            cancellationToken);
        if (enrollment is null || !belongsToParent ||
            enrollment.Status is not (CenterRequestStatus.Pending or CenterRequestStatus.Approved) ||
            (enrollment.Status == CenterRequestStatus.Approved && request.Approve))
            return ServiceResult.NotFound();

        enrollment.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
        enrollment.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.NoContent();
    }

    // ---------- Результаты ----------

    public async Task<ServiceResult> GetResultsAsync(Guid actorId, string centerId, Guid studentId, CancellationToken cancellationToken)
    {
        if (!await db.HasCenterAccessAsync(centerId, actorId, cancellationToken) ||
            !await db.IsEnrolledAsync(centerId, studentId, cancellationToken))
            return ServiceResult.NotFound();
        var results = await db.StudentResults.AsNoTracking()
            .Where(result => result.CenterId == centerId && result.StudentId == studentId)
            .OrderByDescending(result => result.ResultDate)
            .ThenByDescending(result => result.CreatedAt)
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(results.Select(StudentResultRules.ToSummary));
    }

    public async Task<ServiceResult> AddResultAsync(
        Guid actorId,
        string centerId,
        Guid studentId,
        StudentResultRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = StudentResultRules.Validate(request);
        if (validationError is not null)
            return ServiceResult.BadRequest(validationError);
        if (!await db.HasCenterAccessAsync(centerId, actorId, cancellationToken) ||
            !await db.IsEnrolledAsync(centerId, studentId, cancellationToken))
            return ServiceResult.NotFound();

        var result = new StudentResult { StudentId = studentId, CenterId = centerId, CreatedById = actorId };
        StudentResultRules.Apply(result, request);
        db.StudentResults.Add(result);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Created($"/api/center/{centerId}/results/{result.Id}", StudentResultRules.ToSummary(result));
    }

    public async Task<ServiceResult> UpdateResultAsync(
        Guid actorId,
        string centerId,
        Guid resultId,
        StudentResultRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = StudentResultRules.Validate(request);
        if (validationError is not null)
            return ServiceResult.BadRequest(validationError);
        var result = await FindEditableResultAsync(actorId, centerId, resultId, cancellationToken);
        if (result is null)
            return ServiceResult.NotFound();

        StudentResultRules.Apply(result, request);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok(StudentResultRules.ToSummary(result));
    }

    public async Task<ServiceResult> DeleteResultAsync(Guid actorId, string centerId, Guid resultId, CancellationToken cancellationToken)
    {
        var result = await FindEditableResultAsync(actorId, centerId, resultId, cancellationToken);
        if (result is null)
            return ServiceResult.NotFound();
        db.StudentResults.Remove(result);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.NoContent();
    }

    private async Task<StudentResult?> FindEditableResultAsync(Guid actorId, string centerId, Guid resultId, CancellationToken cancellationToken)
    {
        if (!await db.HasCenterAccessAsync(centerId, actorId, cancellationToken))
            return null;
        var result = await db.StudentResults.SingleOrDefaultAsync(
            item => item.Id == resultId && item.CenterId == centerId,
            cancellationToken);
        return result is not null && await db.IsEnrolledAsync(centerId, result.StudentId, cancellationToken)
            ? result
            : null;
    }

    private static bool IsTelegramChatId(string value) =>
        value.Length <= 32 && long.TryParse(value, out _);

    private static string? ValidateCenterApplication(CenterApplicationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 180)
            return "Укажите название центра длиной не более 180 символов";
        if (string.IsNullOrWhiteSpace(request.Category) || request.Category.Trim().Length > 120)
            return "Выберите категорию центра";
        if (string.IsNullOrWhiteSpace(request.District) || request.District.Trim().Length > 100)
            return "Укажите район длиной не более 100 символов";
        if (string.IsNullOrWhiteSpace(request.Address) || request.Address.Trim().Length > 240)
            return "Укажите адрес длиной не более 240 символов";
        if (request.Landmark?.Length > 180 || request.Age?.Length > 80)
            return "Ориентир или возрастная группа слишком длинные";
        if (!string.IsNullOrWhiteSpace(request.Phone) && PhoneNumber.TryNormalize(request.Phone) is null)
            return "Телефон центра: " + PhoneNumber.FormatHint;
        if (request.Lat.HasValue &&
            (!double.IsFinite(request.Lat.Value) || request.Lat.Value is < -90 or > 90) ||
            request.Lng.HasValue &&
            (!double.IsFinite(request.Lng.Value) || request.Lng.Value is < -180 or > 180))
            return "Проверьте координаты центра";
        return null;
    }
}
