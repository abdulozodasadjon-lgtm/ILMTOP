using System.Security.Claims;
using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using static ILMTOP.Domain.Entities.UserRole;

namespace ILMTOP.WebAPI.Endpoints;

internal static class UserAdministrationEndpoints
{
    public static void MapUserAdministrationEndpoints(this WebApplication app)
    {
        // Свой профиль: имя, пол, дата рождения (любой вошедший пользователь)
        app.MapPut("/api/account/profile", (UpdateProfileRequest request, ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.ForUserAsync(context, userId => users.UpdateOwnProfileAsync(userId, request, ct)))
            .RequireAuthorization()
            .RequireRateLimiting("writes");

        // Родитель и ученик
        app.MapGet("/api/parent/children", (ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.ForUserAsync(context, userId => users.GetChildrenAsync(userId, ct)))
            .RequireRoles(Parent);

        app.MapPost("/api/parent/children", (CreateStudentRequest request, ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.ForUserAsync(context, userId => users.CreateChildAsync(userId, request, ct)))
            .RequireRoles(Parent)
            .RequireRateLimiting("writes");

        app.MapGet("/api/parent/children/{studentId:guid}/results", (Guid studentId, ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.ForUserAsync(context, userId => users.GetChildResultsAsync(userId, studentId, ct)))
            .RequireRoles(Parent);

        app.MapGet("/api/student/results", (ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.ForUserAsync(context, userId => users.GetOwnResultsAsync(userId, ct)))
            .RequireRoles(Student);

        // Администрирование
        app.MapGet("/api/admin/users", async (int? page, int? pageSize, string? search, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.GetManagedUsersAsync(UserRole.Admin, PageRequest.From(page, pageSize), search, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        app.MapGet("/api/superadmin/users", async (int? page, int? pageSize, string? search, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.GetManagedUsersAsync(UserRole.SuperAdmin, PageRequest.From(page, pageSize), search, ct)).ToHttpResult(context))
            .RequireRoles(SuperAdmin);

        app.MapPost("/api/admin/users", async (CreateManagedUserRequest request, ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.TryGetRole(out var actorRole)
                    ? (await users.CreateManagedUserAsync(actorRole, request, ct)).ToHttpResult(context)
                    : Results.Forbid())
            .RequireRoles(Admin, SuperAdmin);

        app.MapPatch("/api/admin/users/{userId:guid}/active", async (Guid userId, SetUserActiveRequest request, ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.TryGetRole(out var actorRole)
                    ? (await users.SetUserActiveAsync(actorRole, userId, request, ct)).ToHttpResult(context)
                    : Results.Forbid())
            .RequireRoles(Admin, SuperAdmin);

        app.MapPatch("/api/superadmin/users/{userId:guid}/active", async (Guid userId, SetUserActiveRequest request, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.SetUserActiveAsync(UserRole.SuperAdmin, userId, request, ct)).ToHttpResult(context))
            .RequireRoles(SuperAdmin);

        app.MapPatch("/api/superadmin/users/{userId:guid}/role", async (Guid userId, ChangeUserRoleRequest request, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.ChangeUserRoleAsync(userId, request, ct)).ToHttpResult(context))
            .RequireRoles(SuperAdmin);

        app.MapPatch("/api/admin/students/{studentId:guid}/parent", async (Guid studentId, SetStudentParentRequest request, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.AssignStudentParentAsync(studentId, request, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        // Результаты учеников (админ)
        app.MapGet("/api/admin/students/{studentId:guid}/results", async (Guid studentId, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.GetStudentResultsAsync(studentId, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        app.MapPost("/api/admin/students/{studentId:guid}/results", (Guid studentId, StudentResultRequest request, ClaimsPrincipal user, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                user.ForUserAsync(context, userId => users.AddStudentResultAsync(userId, studentId, request, ct)))
            .RequireRoles(Admin, SuperAdmin);

        app.MapPut("/api/admin/results/{resultId:guid}", async (Guid resultId, StudentResultRequest request, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.UpdateResultAsync(resultId, request, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        app.MapDelete("/api/admin/results/{resultId:guid}", async (Guid resultId, HttpContext context, IUserAdministrationService users, CancellationToken ct) =>
                (await users.DeleteResultAsync(resultId, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);
    }
}
