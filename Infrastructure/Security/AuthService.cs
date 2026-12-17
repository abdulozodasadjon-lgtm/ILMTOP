using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace ILMTOP.Infrastructure.Security;

public sealed class AuthService(IUserRepository users, JwtSettings settings, AppDbContext db) : IAuthService
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var phone = NormalizePhone(request.Phone);
        ValidateCredentials(request.FullName, phone, request.Password);
        var role = string.IsNullOrWhiteSpace(request.Role)
            ? UserRole.Parent
            : Enum.TryParse<UserRole>(request.Role, true, out var selectedRole) &&
              selectedRole is UserRole.Parent or UserRole.Student or UserRole.Teacher or UserRole.Partner
                ? selectedRole
                : throw new ArgumentException("Выберите родителя, ученика, учителя или центр");

        var (gender, birthDate) = ParsePersonalDetails(request.Gender, request.BirthDate);
        if (await users.FindByPhoneAsync(phone, cancellationToken) is not null)
            throw new InvalidOperationException("Этот номер уже зарегистрирован");

        var user = new AppUser
        {
            FullName = request.FullName.Trim(),
            Phone = phone,
            PasswordHash = PasswordHasher.Hash(request.Password)
        };
        user.ChangeRole(role);
        user.SetPersonalDetails(gender, birthDate);

        await users.AddAsync(user, cancellationToken);
        return CreateResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Password))
            throw new UnauthorizedAccessException("Неверный номер телефона или пароль");

        var phone = NormalizePhone(request.Phone);
        var user = await users.FindByPhoneAsync(phone, cancellationToken);
        if (user is null || !user.IsActive || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Неверный номер телефона или пароль");

        return CreateResponse(user);
    }

    public async Task<AppUser> CreatePartnerAsync(
        PartnerCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await CreateUserAsync(
            request.FullName,
            request.Phone,
            request.Password,
            UserRole.Partner,
            null,
            cancellationToken);
    }

    public async Task<AppUser> CreateCenterTeacherAsync(
        CreateCenterTeacherRequest request,
        string centerId,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var phone = NormalizePhone(request.Phone);
        ValidateCredentials(request.FullName, phone, request.Password);
        if (await users.FindByPhoneAsync(phone, cancellationToken) is not null)
            throw new InvalidOperationException("Этот номер уже зарегистрирован");

        var teacher = new AppUser
        {
            FullName = request.FullName.Trim(),
            Phone = phone,
            PasswordHash = PasswordHasher.Hash(request.Password)
        };
        teacher.ChangeRole(UserRole.Teacher);
        db.Users.Add(teacher);
        db.CenterTeacherMemberships.Add(new CenterTeacherMembership
        {
            CenterId = centerId,
            TeacherId = teacher.Id,
            Status = CenterRequestStatus.Approved,
            ReviewedById = ownerId,
            ReviewedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        return teacher;
    }

    public async Task<AppUser> CreateChildAsync(
        CreateStudentRequest request,
        Guid parentId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var parent = await users.FindByIdAsync(parentId, cancellationToken);
        if (parent is null || parent.Role != UserRole.Parent || !parent.IsActive)
            throw new UnauthorizedAccessException("Аккаунт родителя недоступен");

        return await CreateUserAsync(
            request.FullName,
            request.Phone,
            request.Password,
            UserRole.Student,
            parentId,
            cancellationToken,
            request.Gender,
            request.BirthDate);
    }

    public async Task<AppUser> CreateManagedUserAsync(
        CreateManagedUserRequest request,
        UserRole actorRole,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.TryParse<UserRole>(request.Role, true, out var role) || !Enum.IsDefined(role))
            throw new ArgumentException("Указана неизвестная роль");
        if (actorRole == UserRole.Admin && role is not (UserRole.Parent or UserRole.Student))
            throw new UnauthorizedAccessException("Администратор может создавать только родителей и учеников");
        if (actorRole == UserRole.Partner && role != UserRole.Teacher)
            throw new UnauthorizedAccessException("Центр может создавать только аккаунты учителей");
        if (actorRole is not (UserRole.Admin or UserRole.SuperAdmin or UserRole.Partner))
            throw new UnauthorizedAccessException("Недостаточно прав для создания пользователя");

        return await CreateUserAsync(
            request.FullName,
            request.Phone,
            request.Password,
            role,
            request.ParentId,
            cancellationToken,
            request.Gender,
            request.BirthDate);
    }

    public async Task ChangeUserRoleAsync(
        Guid userId,
        UserRole role,
        Guid? parentId,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("Пользователь не найден");

        if (user.Role == UserRole.SuperAdmin && role != UserRole.SuperAdmin &&
            await users.CountActiveByRoleAsync(UserRole.SuperAdmin, cancellationToken) <= 1)
            throw new InvalidOperationException("Нельзя понизить последнего активного SuperAdmin");

        if (role == UserRole.Student && parentId.HasValue)
            await EnsureActiveParentAsync(parentId.Value, cancellationToken);
        else if (role != UserRole.Student && parentId.HasValue)
            throw new ArgumentException("Родителя можно указать только для ученика");

        user.ChangeRole(role);
        if (role == UserRole.Student && parentId.HasValue)
            user.LinkToParent(parentId.Value);
        await users.SaveChangesAsync(cancellationToken);
    }

    public async Task SetUserActiveAsync(
        Guid userId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("Пользователь не найден");

        if (!isActive && user.IsActive && user.Role == UserRole.SuperAdmin &&
            await users.CountActiveByRoleAsync(UserRole.SuperAdmin, cancellationToken) <= 1)
            throw new InvalidOperationException("Нельзя отключить последнего активного SuperAdmin");

        user.SetActive(isActive);
        await users.SaveChangesAsync(cancellationToken);
    }

    public async Task AssignStudentParentAsync(
        Guid studentId,
        Guid? parentId,
        CancellationToken cancellationToken = default)
    {
        var student = await users.FindByIdAsync(studentId, cancellationToken)
            ?? throw new KeyNotFoundException("Ученик не найден");
        if (student.Role != UserRole.Student)
            throw new ArgumentException("Указанный пользователь не является учеником");

        if (parentId.HasValue)
        {
            await EnsureActiveParentAsync(parentId.Value, cancellationToken);
            student.LinkToParent(parentId.Value);
        }
        else
        {
            student.UnlinkFromParent();
        }

        await users.SaveChangesAsync(cancellationToken);
    }

    public async Task EnsureBootstrapAdminAsync(
        string fullName,
        string phone,
        string password,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        if (role is not (UserRole.Admin or UserRole.SuperAdmin))
            throw new ArgumentException("Bootstrap-роль должна быть Admin или SuperAdmin");

        var normalizedPhone = NormalizePhone(phone);
        var existing = await users.FindByPhoneAsync(normalizedPhone, cancellationToken);
        if (existing is not null)
        {
            // Повышаем существующий аккаунт только если он действительно принадлежит владельцу конфигурации:
            // иначе любой, кто заранее зарегистрировал этот номер, получил бы роль администратора.
            if (existing.Role != role && PasswordHasher.Verify(password, existing.PasswordHash))
            {
                existing.ChangeRole(role);
                await users.SaveChangesAsync(cancellationToken);
            }
            return;
        }

        await CreateUserAsync(fullName, normalizedPhone, password, role, null, cancellationToken);
    }

    public async Task EnsureAdminAsync(
        string fullName,
        string phone,
        string password,
        CancellationToken cancellationToken = default)
    {
        await EnsureBootstrapAdminAsync(fullName, phone, password, UserRole.Admin, cancellationToken);
    }

    private async Task<AppUser> CreateUserAsync(
        string fullName,
        string phone,
        string password,
        UserRole role,
        Guid? parentId,
        CancellationToken cancellationToken,
        string? genderValue = null,
        DateOnly? birthDateValue = null)
    {
        var normalizedPhone = NormalizePhone(phone);
        ValidateCredentials(fullName, normalizedPhone, password);
        var (gender, birthDate) = ParsePersonalDetails(genderValue, birthDateValue);
        if (await users.FindByPhoneAsync(normalizedPhone, cancellationToken) is not null)
            throw new InvalidOperationException("Этот номер уже зарегистрирован");

        if (role == UserRole.Student && parentId.HasValue)
            await EnsureActiveParentAsync(parentId.Value, cancellationToken);
        else if (role != UserRole.Student && parentId.HasValue)
            throw new ArgumentException("Родителя можно указать только для ученика");

        var user = new AppUser
        {
            FullName = fullName.Trim(),
            Phone = normalizedPhone,
            PasswordHash = PasswordHasher.Hash(password)
        };
        user.ChangeRole(role);
        user.SetPersonalDetails(gender, birthDate);
        if (parentId.HasValue)
            user.LinkToParent(parentId.Value);
        return await users.AddAsync(user, cancellationToken);
    }

    private async Task EnsureActiveParentAsync(Guid parentId, CancellationToken cancellationToken)
    {
        var parent = await users.FindByIdAsync(parentId, cancellationToken);
        if (parent is null || parent.Role != UserRole.Parent || !parent.IsActive)
            throw new ArgumentException("Указанный пользователь не является активным родителем");
    }

    public string CreateAccessToken(AppUser user) => CreateResponse(user).AccessToken;

    private AuthResponse CreateResponse(AppUser user)
    {
        if (Encoding.UTF8.GetByteCount(settings.Key) < 32)
            throw new InvalidOperationException("JWT signing key must contain at least 32 bytes");

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Name, user.FullName),
            new Claim(JwtRegisteredClaimNames.PhoneNumber, user.Phone),
            new Claim("role", user.Role.ToString())
        };
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            settings.Issuer,
            settings.Audience,
            claims,
            expires: DateTime.UtcNow.AddMinutes(settings.AccessTokenMinutes),
            signingCredentials: credentials);

        return new AuthResponse(user.Id, user.FullName, user.Phone, user.Role.ToString(), new JwtSecurityTokenHandler().WriteToken(token));
    }

    private static (Gender Gender, DateOnly? BirthDate) ParsePersonalDetails(string? gender, DateOnly? birthDate) =>
        (PersonalDetails.ParseGender(gender),
         PersonalDetails.ValidateBirthDate(birthDate, DateOnly.FromDateTime(DateTime.UtcNow)));

    private static void ValidateCredentials(string fullName, string phone, string password)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length > 120)
            throw new ArgumentException("Укажите имя длиной не более 120 символов");
        if (!phone.StartsWith("+992", StringComparison.Ordinal) || phone.Length != 13)
            throw new ArgumentException("Введите номер в формате +992XXXXXXXXX");
        if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 128)
            throw new ArgumentException("Пароль должен содержать от 8 до 128 символов");
    }

    private static string NormalizePhone(string phone) => PhoneNumber.Normalize(phone);
}
