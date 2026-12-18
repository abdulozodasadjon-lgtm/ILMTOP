using System.Security.Claims;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using static ILMTOP.Domain.Entities.UserRole;

namespace ILMTOP.WebAPI.Endpoints;

internal sealed record AuthCookieSettings(bool Secure, int LifetimeMinutes)
{
    public const string Name = "ilm_access_token";

    public void Append(HttpContext context, string token) =>
        context.Response.Cookies.Append(Name, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromMinutes(LifetimeMinutes)
        });
}

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/api/auth/register", async (RegisterRequest request, IAuthService authService, AuthCookieSettings cookie, HttpContext context, CancellationToken ct) =>
            {
                try
                {
                    var result = await authService.RegisterAsync(request, ct);
                    cookie.Append(context, result.AccessToken);
                    return Results.Ok(new { result.Id, result.FullName, result.Phone, result.Role });
                }
                catch (ArgumentException exception)
                {
                    return Results.BadRequest(new { message = exception.Message });
                }
                catch (InvalidOperationException exception)
                {
                    return Results.Conflict(new { message = exception.Message });
                }
            })
            .RequireRateLimiting("auth");

        app.MapPost("/api/auth/login", async (LoginRequest request, IAuthService authService, AuthCookieSettings cookie, HttpContext context, CancellationToken ct) =>
            {
                try
                {
                    var result = await authService.LoginAsync(request, ct);
                    cookie.Append(context, result.AccessToken);
                    return Results.Ok(new { result.Id, result.FullName, result.Phone, result.Role });
                }
                catch (ArgumentException exception)
                {
                    return Results.BadRequest(new { message = exception.Message });
                }
                catch (UnauthorizedAccessException)
                {
                    return Results.Json(new { message = "Неверный номер телефона или пароль" }, statusCode: StatusCodes.Status401Unauthorized);
                }
            })
            .RequireRateLimiting("auth");

        app.MapPost("/api/auth/logout", (HttpContext context) =>
        {
            context.Response.Cookies.Delete(AuthCookieSettings.Name, new CookieOptions { Path = "/" });
            return Results.NoContent();
        });

        app.MapGet("/api/auth/me", async (ClaimsPrincipal user, AppDbContext dbContext, CancellationToken ct) =>
            {
                // Имя, телефон и роль читаем из БД: в токене они могут быть устаревшими.
                if (!user.TryGetUserId(out var userId))
                    return Results.Unauthorized();
                var account = await dbContext.Users.AsNoTracking()
                    .Where(candidate => candidate.Id == userId && candidate.IsActive)
                    .Select(candidate => new { id = candidate.Id, fullName = candidate.FullName, phone = candidate.Phone, role = candidate.Role.ToString(), gender = candidate.Gender.ToString(), birthDate = candidate.BirthDate })
                    .SingleOrDefaultAsync(ct);
                return account is null ? Results.Unauthorized() : Results.Ok(account);
            })
            .RequireAuthorization();

        app.MapPost("/api/admin/partners", async (PartnerCreateRequest request, IAuthService authService, CancellationToken ct) =>
            {
                try
                {
                    var partner = await authService.CreatePartnerAsync(request, ct);
                    return Results.Created($"/api/admin/partners/{partner.Id}", new
                    {
                        partner.Id,
                        partner.FullName,
                        partner.Phone,
                        role = partner.Role.ToString()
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
            })
            .RequireRoles(SuperAdmin);
    }
}
