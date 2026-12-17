using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public static class RoleManagementEndpoints
{
    public static void MapRoleManagementEndpoints(this WebApplication app)
    {
        app.MapGet("/api/parent/children", async (
            ClaimsPrincipal user,
            IUserRepository users,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var parentId))
                return Results.Unauthorized();

            var children = await users.GetForParentAsync(parentId, cancellationToken);
            return Results.Ok(children.Select(ToUserSummary));
        }).RequireAuthorization(policy => policy.RequireRole("Parent"));

        app.MapPost("/api/parent/children", async (
            CreateStudentRequest request,
            ClaimsPrincipal user,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var parentId))
                return Results.Unauthorized();

            try
            {
                var student = await authService.CreateChildAsync(request, parentId, cancellationToken);
                return Results.Created($"/api/parent/children/{student.Id}", ToUserSummary(student));
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { message = exception.Message });
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { message = exception.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization(policy => policy.RequireRole("Parent"));

        app.MapGet("/api/parent/children/{studentId:guid}/results", async (
            Guid studentId,
            ClaimsPrincipal user,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var parentId))
                return Results.Unauthorized();

            var belongsToParent = await dbContext.Users.AsNoTracking().AnyAsync(
                student => student.Id == studentId &&
                           student.Role == UserRole.Student &&
                           student.ParentId == parentId,
                cancellationToken);
            if (!belongsToParent)
                return Results.NotFound();

            var results = await dbContext.StudentResults.AsNoTracking()
                .Where(result => result.StudentId == studentId)
                .OrderByDescending(result => result.ResultDate)
                .ThenByDescending(result => result.CreatedAt)
                .ToArrayAsync(cancellationToken);
            return Results.Ok(results.Select(ToResultSummary));
        }).RequireAuthorization(policy => policy.RequireRole("Parent"));

        app.MapGet("/api/student/results", async (
            ClaimsPrincipal user,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetUserId(user, out var studentId))
                return Results.Unauthorized();

            var results = await dbContext.StudentResults.AsNoTracking()
                .Where(result => result.StudentId == studentId)
                .OrderByDescending(result => result.ResultDate)
                .ThenByDescending(result => result.CreatedAt)
                .ToArrayAsync(cancellationToken);
            return Results.Ok(results.Select(ToResultSummary));
        }).RequireAuthorization(policy => policy.RequireRole("Student"));

        app.MapGet("/api/admin/users", async (
            IUserRepository users,
            CancellationToken cancellationToken) =>
        {
            var allUsers = await users.GetAllAsync(cancellationToken);
            var parentNames = allUsers
                .Where(account => account.Role == UserRole.Parent)
                .ToDictionary(account => account.Id, account => account.FullName);
            var managedUsers = allUsers
                .Where(account => account.Role is UserRole.Parent or UserRole.Student)
                .Select(account => ToManagedUserSummary(account, parentNames));
            return Results.Ok(managedUsers);
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapPost("/api/admin/users", async (
            CreateManagedUserRequest request,
            ClaimsPrincipal user,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetRole(user, out var actorRole))
                return Results.Forbid();

            try
            {
                var account = await authService.CreateManagedUserAsync(request, actorRole, cancellationToken);
                return Results.Created($"/api/admin/users/{account.Id}", ToUserSummary(account));
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { message = exception.Message });
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { message = exception.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapPatch("/api/admin/users/{userId:guid}/active", async (
            Guid userId,
            SetUserActiveRequest request,
            ClaimsPrincipal user,
            IUserRepository users,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            var account = await users.FindByIdAsync(userId, cancellationToken);
            if (account is null)
                return Results.NotFound();
            if (TryGetRole(user, out var actorRole) &&
                actorRole == UserRole.Admin &&
                account.Role is not (UserRole.Parent or UserRole.Student))
                return Results.NotFound();

            try
            {
                await authService.SetUserActiveAsync(userId, request.IsActive, cancellationToken);
                return Results.NoContent();
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { message = exception.Message });
            }
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapGet("/api/admin/students/{studentId:guid}/results", async (
            Guid studentId,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (!await IsStudentAsync(dbContext, studentId, cancellationToken))
                return Results.NotFound();

            var results = await dbContext.StudentResults.AsNoTracking()
                .Where(result => result.StudentId == studentId)
                .OrderByDescending(result => result.ResultDate)
                .ThenByDescending(result => result.CreatedAt)
                .ToArrayAsync(cancellationToken);
            return Results.Ok(results.Select(ToResultSummary));
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapPatch("/api/admin/students/{studentId:guid}/parent", async (
            Guid studentId,
            SetStudentParentRequest request,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            try
            {
                await authService.AssignStudentParentAsync(studentId, request.ParentId, cancellationToken);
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
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapPost("/api/admin/students/{studentId:guid}/results", async (
            Guid studentId,
            StudentResultRequest request,
            ClaimsPrincipal user,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var validationError = ValidateResult(request);
            if (validationError is not null)
                return Results.BadRequest(new { message = validationError });
            if (!TryGetUserId(user, out var adminId))
                return Results.Unauthorized();
            if (!await IsStudentAsync(dbContext, studentId, cancellationToken))
                return Results.NotFound();

            var result = new StudentResult
            {
                StudentId = studentId,
                CreatedById = adminId
            };
            ApplyResult(result, request);
            dbContext.StudentResults.Add(result);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.Created($"/api/admin/results/{result.Id}", ToResultSummary(result));
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapPut("/api/admin/results/{resultId:guid}", async (
            Guid resultId,
            StudentResultRequest request,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var validationError = ValidateResult(request);
            if (validationError is not null)
                return Results.BadRequest(new { message = validationError });

            var result = await dbContext.StudentResults.SingleOrDefaultAsync(
                item => item.Id == resultId,
                cancellationToken);
            if (result is null)
                return Results.NotFound();

            ApplyResult(result, request);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.Ok(ToResultSummary(result));
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapDelete("/api/admin/results/{resultId:guid}", async (
            Guid resultId,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var result = await dbContext.StudentResults.SingleOrDefaultAsync(
                item => item.Id == resultId,
                cancellationToken);
            if (result is null)
                return Results.NotFound();

            dbContext.StudentResults.Remove(result);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

        app.MapGet("/api/superadmin/users", async (
            IUserRepository users,
            CancellationToken cancellationToken) =>
        {
            var allUsers = await users.GetAllAsync(cancellationToken);
            var parentNames = allUsers
                .Where(account => account.Role == UserRole.Parent)
                .ToDictionary(account => account.Id, account => account.FullName);
            return Results.Ok(allUsers.Select(account => ToManagedUserSummary(account, parentNames)));
        })
            .RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));

        app.MapPatch("/api/superadmin/users/{userId:guid}/role", async (
            Guid userId,
            ChangeUserRoleRequest request,
            IAuthService authService,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (!Enum.TryParse<UserRole>(request.Role, true, out var role) || !Enum.IsDefined(role))
                return Results.BadRequest(new { message = "Указана неизвестная роль" });

            try
            {
                if (role != UserRole.Partner &&
                    await dbContext.Centers.AnyAsync(center => center.OwnerId == userId, cancellationToken))
                    return Results.Conflict(new { message = "Сначала передайте центры другому владельцу" });
                await authService.ChangeUserRoleAsync(userId, role, request.ParentId, cancellationToken);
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
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { message = exception.Message });
            }
        }).RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));

        app.MapPatch("/api/superadmin/users/{userId:guid}/active", async (
            Guid userId,
            SetUserActiveRequest request,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            try
            {
                await authService.SetUserActiveAsync(userId, request.IsActive, cancellationToken);
                return Results.NoContent();
            }
            catch (KeyNotFoundException exception)
            {
                return Results.NotFound(new { message = exception.Message });
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { message = exception.Message });
            }
        }).RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));
    }

    private static bool TryGetUserId(ClaimsPrincipal user, out Guid userId) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private static bool TryGetRole(ClaimsPrincipal user, out UserRole role) =>
        Enum.TryParse(user.FindFirstValue("role"), true, out role);

    private static Task<bool> IsStudentAsync(AppDbContext dbContext, Guid studentId, CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking().AnyAsync(
            user => user.Id == studentId && user.Role == UserRole.Student,
            cancellationToken);

    private static string? ValidateResult(StudentResultRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Trim().Length > 120)
            return "Укажите предмет длиной не более 120 символов";
        if (request.Score < 0 || request.MaxScore <= 0 || request.Score > request.MaxScore)
            return "Балл должен быть от 0 до максимального балла";
        if (request.ResultDate == default)
            return "Укажите дату результата";
        if (request.Period?.Length > 80 || request.Comment?.Length > 1000)
            return "Период или комментарий слишком длинный";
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

    private static object ToUserSummary(AppUser user) => new
    {
        user.Id,
        user.FullName,
        user.Phone,
        role = user.Role.ToString(),
        user.ParentId,
        user.IsActive,
        user.CreatedAt
    };

    private static object ToManagedUserSummary(AppUser user, IReadOnlyDictionary<Guid, string> parentNames) => new
    {
        user.Id,
        user.FullName,
        user.Phone,
        role = user.Role.ToString(),
        user.ParentId,
        parentName = user.ParentId.HasValue && parentNames.TryGetValue(user.ParentId.Value, out var name) ? name : null,
        user.IsActive,
        user.CreatedAt
    };

    private static object ToResultSummary(StudentResult result) => new
    {
        result.Id,
        result.StudentId,
        result.Subject,
        result.Score,
        result.MaxScore,
        result.ResultDate,
        result.Period,
        result.Comment,
        result.CreatedAt
    };
}
