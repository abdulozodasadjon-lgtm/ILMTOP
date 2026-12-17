using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public static class CenterPortalEndpoints
{
    public static void MapCenterPortalEndpoints(this WebApplication app)
    {
        app.MapPost("/api/center-applications", async (
            CenterApplicationRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var applicantId))
                return Results.Unauthorized();
            if (await db.CenterApplications.AnyAsync(
                    application => application.ApplicantId == applicantId &&
                                   application.Status == CenterRequestStatus.Pending,
                    cancellationToken))
                return Results.Conflict(new { message = "У вас уже есть заявка, ожидающая проверки" });

            var applicant = await db.Users.SingleOrDefaultAsync(
                account => account.Id == applicantId &&
                           (account.Role == UserRole.Parent || account.Role == UserRole.Partner) &&
                           account.IsActive,
                cancellationToken);
            if (applicant is null)
                return Results.Forbid();

            var application = new CenterApplication { ApplicantId = applicantId };
            if (!string.IsNullOrWhiteSpace(request.CenterId))
            {
                var center = await db.Centers.SingleOrDefaultAsync(
                    item => item.Id == request.CenterId,
                    cancellationToken);
                if (center is null)
                    return Results.NotFound(new { message = "Учебный центр не найден" });
                if (center.OwnerId.HasValue)
                    return Results.Conflict(new { message = "У этого центра уже есть владелец" });
                application = new CenterApplication
                {
                    ApplicantId = applicantId,
                    ExistingCenterId = center.Id
                };
            }
            else
            {
                var validationError = ValidateCenterApplication(request);
                if (validationError is not null)
                    return Results.BadRequest(new { message = validationError });
                var requestedCategory = request.Category!.Trim();
                var categoryName = await db.Categories
                    .Where(category => category.NameRu == requestedCategory || category.Slug == requestedCategory)
                    .Select(category => category.NameRu)
                    .SingleOrDefaultAsync(cancellationToken);
                if (categoryName is null)
                    return Results.BadRequest(new { message = "Выберите категорию из каталога" });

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
                    ProposedLat = request.Lat ?? 38.5598,
                    ProposedLng = request.Lng ?? 68.7870
                };
            }

            db.CenterApplications.Add(application);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Created($"/api/center-applications/{application.Id}", new
            {
                application.Id,
                status = application.Status.ToString(),
                application.CreatedAt
            });
        }).RequireAuthorization(policy => policy.RequireRole("Parent", "Partner"));

        app.MapGet("/api/center-applications/mine", async (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var applicantId))
                return Results.Unauthorized();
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
            return Results.Ok(applications);
        }).RequireAuthorization(policy => policy.RequireRole("Parent", "Partner"));

        app.MapGet("/api/admin/center-applications", async (
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var applications = await db.CenterApplications.AsNoTracking()
                .Where(application => application.Status == CenterRequestStatus.Pending)
                .OrderBy(application => application.CreatedAt)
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
            return Results.Ok(applications);
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapPatch("/api/admin/center-applications/{applicationId:guid}", async (
            Guid applicationId,
            ReviewCenterApplicationRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var reviewerId))
                return Results.Unauthorized();
            if (request.ReviewNote?.Length > 1000)
                return Results.BadRequest(new { message = "Комментарий не должен превышать 1000 символов" });

            var application = await db.CenterApplications.SingleOrDefaultAsync(
                item => item.Id == applicationId,
                cancellationToken);
            if (application is null)
                return Results.NotFound();
            if (application.Status != CenterRequestStatus.Pending)
                return Results.Conflict(new { message = "Заявка уже рассмотрена" });

            var applicant = await db.Users.SingleOrDefaultAsync(
                account => account.Id == application.ApplicantId &&
                           (account.Role == UserRole.Parent || account.Role == UserRole.Partner) &&
                           account.IsActive,
                cancellationToken);
            if (applicant is null)
                return Results.Conflict(new { message = "Аккаунт заявителя недоступен" });

            EducationCenter? center = null;
            if (request.Approve)
            {
                if (application.ExistingCenterId is not null)
                {
                    center = await db.Centers.SingleOrDefaultAsync(
                        item => item.Id == application.ExistingCenterId,
                        cancellationToken);
                    if (center is null)
                        return Results.Conflict(new { message = "Выбранный центр больше не существует" });
                    if (center.OwnerId.HasValue)
                        return Results.Conflict(new { message = "Центр уже подключён другим владельцем" });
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
                        OwnerId = applicant.Id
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

            return Results.Ok(new { application.Id, status = application.Status.ToString() });
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapGet("/api/center/overview", async (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var ownerId))
                return Results.Unauthorized();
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
                    center.Verified
                })
                .ToArrayAsync(cancellationToken);
            return Results.Ok(centers);
        }).RequireAuthorization(policy => policy.RequireRole("Partner"));

        app.MapGet("/api/center/available", async (
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var centers = await db.Centers.AsNoTracking()
                .Where(center => center.OwnerId == null)
                .OrderBy(center => center.Name)
                .Select(center => new { center.Id, center.Name, center.District })
                .ToArrayAsync(cancellationToken);
            return Results.Ok(centers);
        }).RequireAuthorization(policy => policy.RequireRole("Parent", "Partner"));

        app.MapGet("/api/center/{centerId}/teachers", async (
            string centerId,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var ownerId) ||
                !await OwnsCenterAsync(db, centerId, ownerId, cancellationToken))
                return Results.NotFound();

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
            return Results.Ok(teachers);
        }).RequireAuthorization(policy => policy.RequireRole("Partner"));

        app.MapPost("/api/center/{centerId}/teachers", async (
            string centerId,
            CreateCenterTeacherRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var ownerId) ||
                !await OwnsCenterAsync(db, centerId, ownerId, cancellationToken))
                return Results.NotFound();

            try
            {
                var teacher = await authService.CreateCenterTeacherAsync(request, centerId, ownerId, cancellationToken);
                return Results.Created($"/api/center/{centerId}/teachers/{teacher.Id}", new
                {
                    teacher.Id,
                    teacher.FullName,
                    teacher.Phone,
                    status = CenterRequestStatus.Approved.ToString()
                });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { message = exception.Message });
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { message = exception.Message });
            }
        }).RequireAuthorization(policy => policy.RequireRole("Partner"));

        app.MapPatch("/api/center/{centerId}/teacher-requests/{teacherId:guid}", async (
            string centerId,
            Guid teacherId,
            ReviewCenterTeacherRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var ownerId) ||
                !await OwnsCenterAsync(db, centerId, ownerId, cancellationToken))
                return Results.NotFound();
            var membership = await db.CenterTeacherMemberships.SingleOrDefaultAsync(
                item => item.CenterId == centerId && item.TeacherId == teacherId,
                cancellationToken);
            if (membership is null || membership.Status != CenterRequestStatus.Pending)
                return Results.NotFound();

            membership.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
            membership.ReviewedById = ownerId;
            membership.ReviewedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole("Partner"));

        app.MapGet("/api/teacher/centers", async (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var teacherId))
                return Results.Unauthorized();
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
            return Results.Ok(centers);
        }).RequireAuthorization(policy => policy.RequireRole("Teacher"));

        app.MapPost("/api/teacher/center-requests", async (
            TeacherCenterRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var teacherId))
                return Results.Unauthorized();
            if (!await db.Centers.AnyAsync(center => center.Id == request.CenterId, cancellationToken))
                return Results.NotFound(new { message = "Учебный центр не найден" });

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
                return Results.Conflict(new { message = "Вы уже подключены к этому центру" });
            }
            else if (membership.Status == CenterRequestStatus.Pending)
            {
                return Results.Conflict(new { message = "Запрос уже ожидает подтверждения центра" });
            }
            else
            {
                membership.Status = CenterRequestStatus.Pending;
                membership.ReviewedAt = null;
                membership.ReviewedById = null;
            }

            await db.SaveChangesAsync(cancellationToken);
            return Results.Accepted($"/api/teacher/centers", new { status = membership.Status.ToString() });
        }).RequireAuthorization(policy => policy.RequireRole("Teacher"));

        app.MapGet("/api/center/{centerId}/students", async (
            string centerId,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var actorId) ||
                !await HasCenterAccessAsync(db, centerId, actorId, cancellationToken))
                return Results.NotFound();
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
                .ToArrayAsync(cancellationToken);
            return Results.Ok(students);
        }).RequireAuthorization(policy => policy.RequireRole("Partner", "Teacher"));

        app.MapPost("/api/center/{centerId}/student-requests", async (
            string centerId,
            CenterStudentRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var ownerId) ||
                !await OwnsCenterAsync(db, centerId, ownerId, cancellationToken))
                return Results.NotFound();
            var phone = NormalizePhone(request.Phone);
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
                        db.CenterStudentEnrollments.Add(new CenterStudentEnrollment
                        {
                            CenterId = centerId,
                            StudentId = student.Id
                        });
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

            return Results.Accepted($"/api/center/{centerId}/students", new
            {
                message = "Если аккаунт ученика связан с родителем, запрос отправлен родителю на подтверждение."
            });
        }).RequireAuthorization(policy => policy.RequireRole("Partner"));

        app.MapGet("/api/parent/center-enrollment-requests", async (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var parentId))
                return Results.Unauthorized();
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
            return Results.Ok(requests);
        }).RequireAuthorization(policy => policy.RequireRole("Parent"));

        app.MapPatch("/api/parent/center-enrollment-requests/{centerId}/{studentId:guid}", async (
            string centerId,
            Guid studentId,
            ParentCenterEnrollmentDecision request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var parentId))
                return Results.Unauthorized();
            var enrollment = await db.CenterStudentEnrollments.SingleOrDefaultAsync(
                item => item.CenterId == centerId &&
                        item.StudentId == studentId,
                cancellationToken);
            var belongsToParent = await db.Users.AnyAsync(
                student => student.Id == studentId &&
                           student.Role == UserRole.Student &&
                           student.ParentId == parentId,
                cancellationToken);
            if (enrollment is null || !belongsToParent ||
                enrollment.Status is not (CenterRequestStatus.Pending or CenterRequestStatus.Approved) ||
                (enrollment.Status == CenterRequestStatus.Approved && request.Approve))
                return Results.NotFound();

            enrollment.Status = request.Approve ? CenterRequestStatus.Approved : CenterRequestStatus.Rejected;
            enrollment.ReviewedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole("Parent"));

        app.MapGet("/api/center/{centerId}/students/{studentId:guid}/results", async (
            string centerId,
            Guid studentId,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var actorId) ||
                !await HasCenterAccessAsync(db, centerId, actorId, cancellationToken) ||
                !await IsEnrolledAsync(db, centerId, studentId, cancellationToken))
                return Results.NotFound();
            var results = await db.StudentResults.AsNoTracking()
                .Where(result => result.CenterId == centerId && result.StudentId == studentId)
                .OrderByDescending(result => result.ResultDate)
                .ThenByDescending(result => result.CreatedAt)
                .ToArrayAsync(cancellationToken);
            return Results.Ok(results.Select(ToResultSummary));
        }).RequireAuthorization(policy => policy.RequireRole("Partner", "Teacher"));

        app.MapPost("/api/center/{centerId}/students/{studentId:guid}/results", async (
            string centerId,
            Guid studentId,
            StudentResultRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var validationError = ValidateResult(request);
            if (validationError is not null)
                return Results.BadRequest(new { message = validationError });
            if (!TryGetUserId(user, out var actorId) ||
                !await HasCenterAccessAsync(db, centerId, actorId, cancellationToken) ||
                !await IsEnrolledAsync(db, centerId, studentId, cancellationToken))
                return Results.NotFound();

            var result = new StudentResult
            {
                StudentId = studentId,
                CenterId = centerId,
                CreatedById = actorId
            };
            ApplyResult(result, request);
            db.StudentResults.Add(result);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Created($"/api/center/{centerId}/results/{result.Id}", ToResultSummary(result));
        }).RequireAuthorization(policy => policy.RequireRole("Partner", "Teacher"));

        app.MapPut("/api/center/{centerId}/results/{resultId:guid}", async (
            string centerId,
            Guid resultId,
            StudentResultRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var validationError = ValidateResult(request);
            if (validationError is not null)
                return Results.BadRequest(new { message = validationError });
            if (!TryGetUserId(user, out var actorId) ||
                !await HasCenterAccessAsync(db, centerId, actorId, cancellationToken))
                return Results.NotFound();
            var result = await db.StudentResults.SingleOrDefaultAsync(
                item => item.Id == resultId && item.CenterId == centerId,
                cancellationToken);
            if (result is null ||
                !await IsEnrolledAsync(db, centerId, result.StudentId, cancellationToken))
                return Results.NotFound();
            ApplyResult(result, request);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(ToResultSummary(result));
        }).RequireAuthorization(policy => policy.RequireRole("Partner", "Teacher"));

        app.MapDelete("/api/center/{centerId}/results/{resultId:guid}", async (
            string centerId,
            Guid resultId,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var actorId) ||
                !await HasCenterAccessAsync(db, centerId, actorId, cancellationToken))
                return Results.NotFound();
            var result = await db.StudentResults.SingleOrDefaultAsync(
                item => item.Id == resultId && item.CenterId == centerId,
                cancellationToken);
            if (result is null ||
                !await IsEnrolledAsync(db, centerId, result.StudentId, cancellationToken))
                return Results.NotFound();
            db.StudentResults.Remove(result);
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole("Partner", "Teacher"));
    }

    private static bool TryGetUserId(ClaimsPrincipal user, out Guid userId) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private static async Task<bool> OwnsCenterAsync(
        AppDbContext db,
        string centerId,
        Guid ownerId,
        CancellationToken cancellationToken) =>
        await db.Centers.AnyAsync(
            center => center.Id == centerId && center.OwnerId == ownerId,
            cancellationToken);

    private static async Task<bool> HasCenterAccessAsync(
        AppDbContext db,
        string centerId,
        Guid userId,
        CancellationToken cancellationToken) =>
        await OwnsCenterAsync(db, centerId, userId, cancellationToken) ||
        await db.CenterTeacherMemberships.AnyAsync(
            membership => membership.CenterId == centerId &&
                          membership.TeacherId == userId &&
                          membership.Status == CenterRequestStatus.Approved,
            cancellationToken);

    private static Task<bool> IsEnrolledAsync(
        AppDbContext db,
        string centerId,
        Guid studentId,
        CancellationToken cancellationToken) =>
        db.Users.AnyAsync(student =>
            student.Id == studentId &&
            student.Role == UserRole.Student &&
            student.IsActive &&
            db.CenterStudentEnrollments.Any(enrollment =>
                enrollment.CenterId == centerId &&
                enrollment.StudentId == studentId &&
                enrollment.Status == CenterRequestStatus.Approved),
            cancellationToken);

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
        if (request.Lat.HasValue &&
            (!double.IsFinite(request.Lat.Value) || request.Lat.Value is < -90 or > 90) ||
            request.Lng.HasValue &&
            (!double.IsFinite(request.Lng.Value) || request.Lng.Value is < -180 or > 180))
            return "Проверьте координаты центра";
        return null;
    }

    private static string? ValidateResult(StudentResultRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Trim().Length > 120)
            return "Укажите предмет длиной не более 120 символов";
        if (request.Score < 0 || request.MaxScore <= 0 || request.Score > request.MaxScore)
            return "Балл должен быть от 0 до максимального балла";
        if (request.ResultDate == default)
            return "Укажите дату результата";
        if (request.Period?.Length > 80 || request.Comment?.Length > 1000)
            return "Период или комментарий слишком длинные";
        return null;
    }

    private static void ApplyResult(StudentResult result, StudentResultRequest request) =>
        result.Update(
            request.Subject.Trim(),
            request.Score,
            request.MaxScore,
            request.ResultDate,
            string.IsNullOrWhiteSpace(request.Period) ? null : request.Period.Trim(),
            string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim());

    private static object ToResultSummary(StudentResult result) => new
    {
        result.Id,
        result.StudentId,
        result.CenterId,
        result.Subject,
        result.Score,
        result.MaxScore,
        result.ResultDate,
        result.Period,
        result.Comment,
        result.CreatedAt
    };
}
