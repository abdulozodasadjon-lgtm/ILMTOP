using System.Security.Claims;
using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using static ILMTOP.Domain.Entities.UserRole;

namespace ILMTOP.WebAPI.Endpoints;

internal static class CenterPortalEndpoints
{
    public static void MapCenterPortalEndpoints(this WebApplication app)
    {
        // Заявки на подключение центра
        app.MapPost("/api/center-applications", (CenterApplicationRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.SubmitApplicationAsync(userId, request, ct)))
            .RequireRoles(Parent, Partner)
            .RequireRateLimiting("writes");

        app.MapGet("/api/center-applications/mine", (ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.GetMyApplicationsAsync(userId, ct)))
            .RequireRoles(Parent, Partner);

        app.MapGet("/api/admin/center-applications", async (int? page, int? pageSize, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                (await portal.GetPendingApplicationsAsync(PageRequest.From(page, pageSize), ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        app.MapPatch("/api/admin/center-applications/{applicationId:guid}", (Guid applicationId, ReviewCenterApplicationRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.ReviewApplicationAsync(userId, applicationId, request, ct)))
            .RequireRoles(Admin, SuperAdmin);

        app.MapPut("/api/admin/centers/{centerId}/owner", async (string centerId, AssignCenterOwnerRequest request, AdminService adminService, CancellationToken ct) =>
            {
                try
                {
                    await adminService.AssignCenterOwnerAsync(centerId, request.PartnerId, ct);
                    return Results.NoContent();
                }
                catch (ArgumentException exception)
                {
                    return Results.BadRequest(new { message = exception.Message });
                }
                catch (KeyNotFoundException exception)
                {
                    return Results.NotFound(new { message = exception.Message });
                }
            })
            .RequireRoles(SuperAdmin);

        // Центр владельца
        app.MapGet("/api/center/overview", (ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.GetOwnedCentersAsync(userId, ct)))
            .RequireRoles(Partner);

        app.MapGet("/api/center/available", async (HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                (await portal.GetUnownedCentersAsync(ct)).ToHttpResult(context))
            .RequireRoles(Parent, Partner);

        app.MapPut("/api/center/{centerId}/profile", (string centerId, UpdateCenterProfileRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.UpdateCenterProfileAsync(userId, centerId, request, ct)))
            .RequireRoles(Partner);

        app.MapPost("/api/center/{centerId}/photo", (string centerId, IFormFile photo, ClaimsPrincipal user, HttpContext context, ICenterMediaService media, CancellationToken ct) =>
                user.ForUserAsync(context, async userId =>
                {
                    await using var stream = photo.OpenReadStream();
                    return await media.SavePhotoAsync(userId, centerId, stream, photo.Length, ct);
                }))
            .RequireRoles(Partner)
            .RequireRateLimiting("writes")
            // Cookie авторизации с SameSite=Lax не уходит с чужих сайтов на POST, поэтому отдельный antiforgery-токен не нужен.
            .DisableAntiforgery();

        app.MapDelete("/api/center/{centerId}/photo", (string centerId, ClaimsPrincipal user, HttpContext context, ICenterMediaService media, CancellationToken ct) =>
                user.ForUserAsync(context, userId => media.DeletePhotoAsync(userId, centerId, ct)))
            .RequireRoles(Partner);

        // Учителя
        app.MapGet("/api/center/{centerId}/teachers", (string centerId, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.GetTeachersAsync(userId, centerId, ct)))
            .RequireRoles(Partner);

        app.MapPost("/api/center/{centerId}/teachers", (string centerId, CreateCenterTeacherRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.CreateTeacherAsync(userId, centerId, request, ct)))
            .RequireRoles(Partner);

        app.MapPatch("/api/center/{centerId}/teacher-requests/{teacherId:guid}", (string centerId, Guid teacherId, ReviewCenterTeacherRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.ReviewTeacherAsync(userId, centerId, teacherId, request, ct)))
            .RequireRoles(Partner);

        app.MapGet("/api/teacher/centers", (ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.GetTeacherCentersAsync(userId, ct)))
            .RequireRoles(Teacher);

        app.MapPost("/api/teacher/center-requests", (TeacherCenterRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.RequestTeacherAccessAsync(userId, request, ct)))
            .RequireRoles(Teacher);

        // Ученики
        app.MapGet("/api/center/{centerId}/students", (string centerId, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.GetStudentsAsync(userId, centerId, ct)))
            .RequireRoles(Partner, Teacher);

        app.MapPost("/api/center/{centerId}/student-requests", (string centerId, CenterStudentRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.RequestStudentAsync(userId, centerId, request, ct)))
            .RequireRoles(Partner);

        app.MapGet("/api/parent/center-enrollment-requests", (ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.GetEnrollmentRequestsForParentAsync(userId, ct)))
            .RequireRoles(Parent);

        app.MapPatch("/api/parent/center-enrollment-requests/{centerId}/{studentId:guid}", (string centerId, Guid studentId, ParentCenterEnrollmentDecision request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.DecideEnrollmentAsync(userId, centerId, studentId, request, ct)))
            .RequireRoles(Parent);

        // Результаты
        app.MapGet("/api/center/{centerId}/students/{studentId:guid}/results", (string centerId, Guid studentId, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.GetResultsAsync(userId, centerId, studentId, ct)))
            .RequireRoles(Partner, Teacher);

        app.MapPost("/api/center/{centerId}/students/{studentId:guid}/results", (string centerId, Guid studentId, StudentResultRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.AddResultAsync(userId, centerId, studentId, request, ct)))
            .RequireRoles(Partner, Teacher);

        app.MapPut("/api/center/{centerId}/results/{resultId:guid}", (string centerId, Guid resultId, StudentResultRequest request, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.UpdateResultAsync(userId, centerId, resultId, request, ct)))
            .RequireRoles(Partner, Teacher);

        app.MapDelete("/api/center/{centerId}/results/{resultId:guid}", (string centerId, Guid resultId, ClaimsPrincipal user, HttpContext context, ICenterPortalService portal, CancellationToken ct) =>
                user.ForUserAsync(context, userId => portal.DeleteResultAsync(userId, centerId, resultId, ct)))
            .RequireRoles(Partner, Teacher);
    }
}
