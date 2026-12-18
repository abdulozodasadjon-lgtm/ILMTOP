using System.Security.Claims;
using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using static ILMTOP.Domain.Entities.UserRole;

namespace ILMTOP.WebAPI.Endpoints;

internal static class AccountRequestEndpoints
{
    public static void MapAccountRequestEndpoints(this WebApplication app)
    {
        app.MapGet("/api/student/parent-link-status", (ClaimsPrincipal user, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                user.ForUserAsync(context, userId => requests.GetParentLinkStatusAsync(userId, ct)))
            .RequireRoles(Student);

        app.MapPost("/api/student/parent-link-requests", (CreateStudentParentLinkRequest request, ClaimsPrincipal user, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                user.ForUserAsync(context, userId => requests.RequestParentLinkAsync(userId, request, ct)))
            .RequireRoles(Student)
            .RequireRateLimiting("writes");

        app.MapGet("/api/parent/student-link-requests", (ClaimsPrincipal user, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                user.ForUserAsync(context, userId => requests.GetPendingStudentLinksAsync(userId, ct)))
            .RequireRoles(Parent);

        app.MapPatch("/api/parent/student-link-requests/{studentId:guid}", (Guid studentId, ParentReviewStudentLinkRequest request, ClaimsPrincipal user, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                user.ForUserAsync(context, userId => requests.ReviewStudentLinkAsync(userId, studentId, request, ct)))
            .RequireRoles(Parent);

        app.MapGet("/api/account/admin-application", (ClaimsPrincipal user, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                user.ForUserAsync(context, userId => requests.GetAdminApplicationAsync(userId, ct)))
            .RequireRoles(Parent, Student, Teacher, Partner);

        app.MapPost("/api/account/admin-application", (AdminRoleApplicationRequest request, ClaimsPrincipal user, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                user.ForUserAsync(context, userId => requests.SubmitAdminApplicationAsync(userId, request, ct)))
            .RequireRoles(Parent, Student, Teacher, Partner);

        app.MapGet("/api/superadmin/admin-applications", async (int? page, int? pageSize, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                (await requests.GetPendingAdminApplicationsAsync(PageRequest.From(page, pageSize), ct)).ToHttpResult(context))
            .RequireRoles(SuperAdmin);

        app.MapPatch("/api/superadmin/admin-applications/{applicationId:guid}", (Guid applicationId, ReviewAdminRoleApplicationRequest request, ClaimsPrincipal user, HttpContext context, IAccountRequestService requests, CancellationToken ct) =>
                user.ForUserAsync(context, userId => requests.ReviewAdminApplicationAsync(userId, applicationId, request, ct)))
            .RequireRoles(SuperAdmin);
    }
}
