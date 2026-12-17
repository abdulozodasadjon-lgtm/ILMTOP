using ILMTOP.Application.DTOs;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using ILMTOP.Infrastructure.Security;
using ILMTOP.Tests.Fakes;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Tests;

public class AuthServiceTests
{
    private const string Password = "Correct-Password-1";

    private static AuthService CreateService(InMemoryUserRepository users)
    {
        // Эти тесты не обращаются к базе: контекст нужен только конструктору.
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=unused")
            .Options);
        var settings = new JwtSettings { Key = new string('k', 48), AccessTokenMinutes = 60 };
        return new AuthService(users, settings, db);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("SuperAdmin")]
    [InlineData("Unknown")]
    public async Task RegisterAsync_RejectsPrivilegedOrUnknownRoles(string role)
    {
        var service = CreateService(new InMemoryUserRepository());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(new RegisterRequest("Тест", "+992900000010", Password, role)));
    }

    [Fact]
    public async Task RegisterAsync_RejectsDuplicatePhoneInAnyFormat()
    {
        var users = new InMemoryUserRepository();
        var service = CreateService(users);
        await service.RegisterAsync(new RegisterRequest("Первый", "+992 90 000 00 11", Password));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterAsync(new RegisterRequest("Второй", "900000011", Password)));
    }

    [Fact]
    public async Task LoginAsync_RejectsWrongPasswordAndInactiveAccount()
    {
        var users = new InMemoryUserRepository();
        var service = CreateService(users);
        await service.RegisterAsync(new RegisterRequest("Родитель", "+992900000012", Password));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginRequest("+992900000012", "wrong-password")));

        users.Users.Single().SetActive(false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginRequest("+992900000012", Password)));
    }

    [Fact]
    public async Task EnsureBootstrapAdmin_DoesNotPromoteForeignAccountWithSamePhone()
    {
        var users = new InMemoryUserRepository();
        var service = CreateService(users);
        await service.RegisterAsync(new RegisterRequest("Чужой", "+992900000001", "attacker-password"));

        await service.EnsureBootstrapAdminAsync("Admin", "+992900000001", Password, UserRole.SuperAdmin);

        Assert.Equal(UserRole.Parent, users.Users.Single().Role);
    }

    [Fact]
    public async Task EnsureBootstrapAdmin_PromotesOwnerWhoKnowsThePassword()
    {
        var users = new InMemoryUserRepository();
        var service = CreateService(users);
        await service.RegisterAsync(new RegisterRequest("Владелец", "+992900000001", Password));

        await service.EnsureBootstrapAdminAsync("Admin", "+992900000001", Password, UserRole.SuperAdmin);

        Assert.Equal(UserRole.SuperAdmin, users.Users.Single().Role);
    }

    [Fact]
    public async Task ChangeUserRole_KeepsLastSuperAdmin()
    {
        var users = new InMemoryUserRepository();
        var service = CreateService(users);
        await service.EnsureBootstrapAdminAsync("Admin", "+992900000001", Password, UserRole.SuperAdmin);
        var admin = users.Users.Single();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ChangeUserRoleAsync(admin.Id, UserRole.Parent, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SetUserActiveAsync(admin.Id, false));
    }
}
