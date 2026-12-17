using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

public sealed class UserAdministrationService(AppDbContext db, IAuthService authService) : IUserAdministrationService
{
    public async Task<ServiceResult> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken)
    {
        var children = await db.Users.AsNoTracking()
            .Where(user => user.ParentId == parentId && user.Role == UserRole.Student)
            .OrderBy(user => user.FullName)
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(children.Select(ToUserSummary));
    }

    public async Task<ServiceResult> CreateChildAsync(Guid parentId, CreateStudentRequest request, CancellationToken cancellationToken)
    {
        return await RunAsync(async () =>
        {
            var student = await authService.CreateChildAsync(request, parentId, cancellationToken);
            return ServiceResult.Created($"/api/parent/children/{student.Id}", ToUserSummary(student));
        });
    }

    public async Task<ServiceResult> GetChildResultsAsync(Guid parentId, Guid studentId, CancellationToken cancellationToken)
    {
        var belongsToParent = await db.Users.AsNoTracking().AnyAsync(
            student => student.Id == studentId && student.Role == UserRole.Student && student.ParentId == parentId,
            cancellationToken);
        return belongsToParent
            ? ServiceResult.Ok(await GetResultsForStudentAsync(studentId, cancellationToken))
            : ServiceResult.NotFound();
    }

    public async Task<ServiceResult> GetOwnResultsAsync(Guid studentId, CancellationToken cancellationToken) =>
        ServiceResult.Ok(await GetResultsForStudentAsync(studentId, cancellationToken));

    public async Task<ServiceResult> GetManagedUsersAsync(
        UserRole actorRole,
        PageRequest page,
        string? search,
        CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        // Admin видит только родителей и учеников, SuperAdmin — всех.
        if (actorRole != UserRole.SuperAdmin)
            query = query.Where(user => user.Role == UserRole.Parent || user.Role == UserRole.Student);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var digits = new string(term.Where(char.IsDigit).ToArray());
            query = query.Where(user =>
                EF.Functions.ILike(user.FullName, "%" + EscapeLike(term) + "%", "\\") ||
                (digits.Length >= 3 && user.Phone.Contains(digits)));
        }

        var total = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(user => new
            {
                user.Id,
                user.FullName,
                user.Phone,
                role = user.Role.ToString(),
                user.ParentId,
                parentName = db.Users.Where(parent => parent.Id == user.ParentId).Select(parent => parent.FullName).FirstOrDefault(),
                user.IsActive,
                user.CreatedAt,
                gender = user.Gender.ToString(),
                user.BirthDate
            })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(new PagedValue(users, total));
    }

    public Task<ServiceResult> CreateManagedUserAsync(UserRole actorRole, CreateManagedUserRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var account = await authService.CreateManagedUserAsync(request, actorRole, cancellationToken);
            return ServiceResult.Created($"/api/admin/users/{account.Id}", ToUserSummary(account));
        });

    public async Task<ServiceResult> SetUserActiveAsync(
        UserRole actorRole,
        Guid userId,
        SetUserActiveRequest request,
        CancellationToken cancellationToken)
    {
        var account = await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);
        if (account is null)
            return ServiceResult.NotFound();
        // Для Admin чужие роли «не существуют»: не раскрываем, что такой аккаунт есть.
        if (actorRole != UserRole.SuperAdmin && account.Role is not (UserRole.Parent or UserRole.Student))
            return ServiceResult.NotFound();

        return await RunAsync(async () =>
        {
            await authService.SetUserActiveAsync(userId, request.IsActive, cancellationToken);
            return ServiceResult.NoContent();
        });
    }

    public Task<ServiceResult> AssignStudentParentAsync(Guid studentId, SetStudentParentRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            await authService.AssignStudentParentAsync(studentId, request.ParentId, cancellationToken);
            return ServiceResult.NoContent();
        });

    public async Task<ServiceResult> ChangeUserRoleAsync(Guid userId, ChangeUserRoleRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<UserRole>(request.Role, true, out var role) || !Enum.IsDefined(role))
            return ServiceResult.BadRequest("Указана неизвестная роль");
        if (role != UserRole.Partner &&
            await db.Centers.AnyAsync(center => center.OwnerId == userId, cancellationToken))
            return ServiceResult.Conflict("Сначала передайте центры другому владельцу");

        return await RunAsync(async () =>
        {
            await authService.ChangeUserRoleAsync(userId, role, request.ParentId, cancellationToken);
            return ServiceResult.NoContent();
        });
    }

    public async Task<ServiceResult> GetStudentResultsAsync(Guid studentId, CancellationToken cancellationToken) =>
        await IsStudentAsync(studentId, cancellationToken)
            ? ServiceResult.Ok(await GetResultsForStudentAsync(studentId, cancellationToken))
            : ServiceResult.NotFound();

    public async Task<ServiceResult> AddStudentResultAsync(
        Guid adminId,
        Guid studentId,
        StudentResultRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = StudentResultRules.Validate(request);
        if (validationError is not null)
            return ServiceResult.BadRequest(validationError);
        if (!await IsStudentAsync(studentId, cancellationToken))
            return ServiceResult.NotFound();

        var result = new StudentResult { StudentId = studentId, CreatedById = adminId };
        StudentResultRules.Apply(result, request);
        db.StudentResults.Add(result);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Created($"/api/admin/results/{result.Id}", StudentResultRules.ToSummary(result));
    }

    public async Task<ServiceResult> UpdateResultAsync(Guid resultId, StudentResultRequest request, CancellationToken cancellationToken)
    {
        var validationError = StudentResultRules.Validate(request);
        if (validationError is not null)
            return ServiceResult.BadRequest(validationError);
        var result = await db.StudentResults.SingleOrDefaultAsync(item => item.Id == resultId, cancellationToken);
        if (result is null)
            return ServiceResult.NotFound();
        StudentResultRules.Apply(result, request);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok(StudentResultRules.ToSummary(result));
    }

    public async Task<ServiceResult> DeleteResultAsync(Guid resultId, CancellationToken cancellationToken)
    {
        var result = await db.StudentResults.SingleOrDefaultAsync(item => item.Id == resultId, cancellationToken);
        if (result is null)
            return ServiceResult.NotFound();
        db.StudentResults.Remove(result);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.NoContent();
    }

    private async Task<object[]> GetResultsForStudentAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var results = await db.StudentResults.AsNoTracking()
            .Where(result => result.StudentId == studentId)
            .OrderByDescending(result => result.ResultDate)
            .ThenByDescending(result => result.CreatedAt)
            .ToArrayAsync(cancellationToken);
        return results.Select(StudentResultRules.ToSummary).ToArray();
    }

    private Task<bool> IsStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().AnyAsync(user => user.Id == studentId && user.Role == UserRole.Student, cancellationToken);

    /// <summary>Переводит исключения правил AuthService в ответы API.</summary>
    private static async Task<ServiceResult> RunAsync(Func<Task<ServiceResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException exception)
        {
            return ServiceResult.BadRequest(exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            return ServiceResult.NotFound(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceResult.Conflict(exception.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return ServiceResult.Forbidden();
        }
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static object ToUserSummary(AppUser user) => new
    {
        user.Id,
        user.FullName,
        user.Phone,
        role = user.Role.ToString(),
        user.ParentId,
        user.IsActive,
        user.CreatedAt,
        gender = user.Gender.ToString(),
        user.BirthDate
    };

    public async Task<ServiceResult> UpdateOwnProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        if (request is null)
            return ServiceResult.BadRequest("Заполните профиль");
        var user = await db.Users.SingleOrDefaultAsync(account => account.Id == userId && account.IsActive, cancellationToken);
        if (user is null)
            return ServiceResult.NotFound();
        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length > 120)
            return ServiceResult.BadRequest("Укажите имя длиной не более 120 символов");
        try
        {
            var gender = PersonalDetails.ParseGender(request.Gender);
            var birthDate = PersonalDetails.ValidateBirthDate(request.BirthDate, DateOnly.FromDateTime(DateTime.UtcNow));
            user.Rename(request.FullName);
            user.SetPersonalDetails(gender, birthDate);
        }
        catch (ArgumentException error)
        {
            return ServiceResult.BadRequest(error.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok(ToUserSummary(user));
    }
}
