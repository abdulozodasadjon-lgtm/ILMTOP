using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using ILMTOP.Domain.Entities;
using ILMTOP.Domain.Filters;
using ILMTOP.Infrastructure;
using ILMTOP.Infrastructure.Persistence;
using ILMTOP.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

const string AuthCookieName = "ilm_access_token";

var builder = WebApplication.CreateBuilder(args);
var isDevelopment = builder.Environment.IsDevelopment();
var accessTokenMinutes = int.TryParse(builder.Configuration["Jwt:AccessTokenMinutes"], out var configuredMinutes) && configuredMinutes > 0
    ? configuredMinutes
    : 60;
var jwtKey = builder.Configuration["Jwt:Key"] ?? string.Empty;
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Set Jwt:Key to a secret containing at least 32 bytes.");

if (!builder.Environment.IsDevelopment())
{
    // Значения из README/appsettings общеизвестны: в production с ними запускаться нельзя.
    string[] knownDevelopmentSecrets =
    [
        "local-development-only-signing-key-change-this-2026",
        "replace-this-local-development-key-with-a-random-value",
        "ChangeMe-Admin-2026"
    ];
    if (knownDevelopmentSecrets.Contains(jwtKey) ||
        knownDevelopmentSecrets.Contains(builder.Configuration["SeedAdmin:Password"]))
        throw new InvalidOperationException(
            "Jwt:Key и SeedAdmin:Password содержат значения для разработки. Задайте собственные секреты.");
}

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
var writePermitLimit = builder.Configuration.GetValue("RateLimiting:WritePermitLimit", 30);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Слишком много попыток. Подождите минуту и попробуйте снова." },
            cancellationToken);
    };
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authPermitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.AddPolicy("writes", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = writePermitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "ILMTOP",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "ILMTOP",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            RoleClaimType = "role",
            NameClaimType = JwtRegisteredClaimNames.Name,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Token))
                    context.Token = context.Request.Cookies[AuthCookieName];
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                if (!Guid.TryParse(context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
                {
                    context.Fail("Invalid account identifier");
                    return;
                }

                var dbContext = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var account = await dbContext.Users.AsNoTracking()
                    .SingleOrDefaultAsync(user => user.Id == userId, context.HttpContext.RequestAborted);
                if (account is null || !account.IsActive)
                {
                    context.Fail("Account is unavailable");
                    return;
                }

                if (context.Principal?.Identity is not ClaimsIdentity identity)
                {
                    context.Fail("Invalid account identity");
                    return;
                }

                foreach (var roleClaim in identity.FindAll("role").ToArray())
                    identity.RemoveClaim(roleClaim);
                identity.AddClaim(new Claim("role", account.Role.ToString()));

                // Скользящая сессия: если до истечения токена осталось меньше половины срока,
                // выдаём новый, чтобы активного пользователя не выкидывало из кабинета.
                if (context.SecurityToken is { } token &&
                    context.Request.Cookies.ContainsKey(AuthCookieName) &&
                    token.ValidTo - DateTime.UtcNow < TimeSpan.FromMinutes(accessTokenMinutes / 2.0))
                {
                    var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
                    SetAuthCookie(context.HttpContext, authService.CreateAccessToken(account), isDevelopment, accessTokenMinutes);
                }
            }
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, message) = exception switch
    {
        BadHttpRequestException => (StatusCodes.Status400BadRequest, "Некорректный запрос"),
        DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Данные уже изменились. Обновите страницу."),
        DbUpdateException => (StatusCodes.Status409Conflict, "Не удалось сохранить данные: возможно, запись уже существует."),
        OperationCanceledException => (499, "Запрос отменён"),
        _ => (StatusCodes.Status500InternalServerError, "Внутренняя ошибка сервера. Попробуйте позже.")
    };
    if (status == StatusCodes.Status500InternalServerError)
        context.RequestServices.GetRequiredService<ILogger<Program>>()
            .LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
    context.Response.StatusCode = status;
    await context.Response.WriteAsJsonAsync(new { message });
}));

if (app.Environment.IsDevelopment())
    app.MapOpenApi();
else
    app.UseHsts();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(self)";
    headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self' https://unpkg.com; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com https://unpkg.com; " +
        "font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data: blob: https:; " +
        "connect-src 'self'; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();

    var adminPhone = app.Configuration["SeedAdmin:Phone"];
    var adminPassword = app.Configuration["SeedAdmin:Password"];
    if (!string.IsNullOrWhiteSpace(adminPhone) && !string.IsNullOrWhiteSpace(adminPassword))
    {
        var roleValue = app.Configuration["SeedAdmin:Role"] ?? nameof(UserRole.Admin);
        if (!Enum.TryParse<UserRole>(roleValue, true, out var seedRole) ||
            seedRole is not (UserRole.Admin or UserRole.SuperAdmin))
            throw new InvalidOperationException("SeedAdmin:Role must be Admin or SuperAdmin.");

        var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
        await authService.EnsureBootstrapAdminAsync(
            app.Configuration["SeedAdmin:FullName"] ?? "ILMTOP Admin",
            adminPhone,
            adminPassword,
            seedRole);
    }
}

app.MapGet("/api/health", async (AppDbContext dbContext, CancellationToken cancellationToken) =>
{
    var connected = await dbContext.Database.CanConnectAsync(cancellationToken);
    return connected
        ? Results.Ok(new { status = "healthy", database = "connected" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/api/categories", async (CatalogService service, CancellationToken cancellationToken) =>
{
    var categories = await service.GetCategoriesAsync(cancellationToken);
    return Results.Ok(categories.Select(x => new
    {
        id = x.Id,
        name = x.NameRu,
        nameTj = x.NameTj,
        icon = x.Icon,
        count = x.Count,
        slug = x.Slug
    }));
});

app.MapGet("/api/centers", async (
    string? category,
    string? district,
    int? age,
    CatalogService service,
    CancellationToken cancellationToken) =>
{
    var centers = await service.SearchAsync(new CenterFilter(category, district, age), cancellationToken);
    return Results.Ok(centers.Select(x => new
    {
        id = x.Id,
        name = x.Name,
        district = x.District,
        landmark = x.Landmark,
        address = x.Address,
        rating = x.Rating,
        reviews = x.Reviews,
        minPrice = x.MinPrice,
        discount = x.Discount,
        freeTrial = x.FreeTrial,
        verified = x.Verified,
        category = x.Category,
        age = x.Age,
        image = x.Image,
        lat = x.Lat,
        lng = x.Lng
    }));
});

app.MapPost("/api/leads", async (
    LeadRequest request,
    LeadService service,
    ClaimsPrincipal user,
    AppDbContext dbContext,
    CancellationToken cancellationToken) =>
{
    if (!Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
        return Results.Unauthorized();
    var account = await dbContext.Users.SingleOrDefaultAsync(
        candidate => candidate.Id == userId && candidate.IsActive,
        cancellationToken);
    if (account is null)
        return Results.Unauthorized();

    AppUser? parent;
    if (account.Role == UserRole.Parent)
        parent = account;
    else if (account.Role == UserRole.Student && account.ParentId.HasValue)
        parent = await dbContext.Users.SingleOrDefaultAsync(
            candidate => candidate.Id == account.ParentId.Value &&
                         candidate.Role == UserRole.Parent &&
                         candidate.IsActive,
            cancellationToken);
    else
        parent = null;

    if (parent is null)
        return Results.Json(new
        {
            message = account.Role == UserRole.Student
                ? "Сначала отправьте запрос родителю и дождитесь подтверждения."
                : "Записаться могут только родители и ученики, связанные с родителем."
        }, statusCode: StatusCodes.Status403Forbidden);

    try
    {
        var leadRequest = request with { ParentName = parent.FullName, Phone = parent.Phone };
        var response = await service.CreateAsync(leadRequest, parent.Id, cancellationToken);
        return Results.Ok(response);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
}).RequireAuthorization(policy => policy.RequireRole("Parent", "Student"))
  .RequireRateLimiting("writes");

app.MapPost("/api/auth/register", async (
    RegisterRequest request,
    IAuthService authService,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    try
    {
        var result = await authService.RegisterAsync(request, cancellationToken);
        SetAuthCookie(context, result.AccessToken, isDevelopment, accessTokenMinutes);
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
}).RequireRateLimiting("auth");

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    IAuthService authService,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    try
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        SetAuthCookie(context, result.AccessToken, isDevelopment, accessTokenMinutes);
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
}).RequireRateLimiting("auth");

app.MapPost("/api/auth/logout", (HttpContext context) =>
{
    context.Response.Cookies.Delete(AuthCookieName, new CookieOptions { Path = "/" });
    return Results.NoContent();
});

app.MapGet("/api/auth/me", async (ClaimsPrincipal user, AppDbContext dbContext, CancellationToken cancellationToken) =>
{
    // Имя, телефон и роль читаем из БД: в токене они могут быть устаревшими.
    if (!Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
        return Results.Unauthorized();
    var account = await dbContext.Users.AsNoTracking()
        .Where(candidate => candidate.Id == userId && candidate.IsActive)
        .Select(candidate => new { id = candidate.Id, fullName = candidate.FullName, phone = candidate.Phone, role = candidate.Role.ToString() })
        .SingleOrDefaultAsync(cancellationToken);
    return account is null ? Results.Unauthorized() : Results.Ok(account);
}).RequireAuthorization();

app.MapGet("/api/parent/leads", async (
    ClaimsPrincipal user,
    ILeadRepository leads,
    CancellationToken cancellationToken) =>
{
    if (!Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var parentId))
        return Results.Unauthorized();

    return Results.Ok(await leads.GetForParentAsync(parentId, cancellationToken));
}).RequireAuthorization(policy => policy.RequireRole("Parent"));

app.MapGet("/api/partner/leads", async (
    ClaimsPrincipal user,
    ILeadRepository leads,
    CancellationToken cancellationToken) =>
{
    if (!Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var partnerId))
        return Results.Unauthorized();

    return Results.Ok(await leads.GetForPartnerAsync(partnerId, cancellationToken));
}).RequireAuthorization(policy => policy.RequireRole("Partner"));

app.MapGet("/api/admin/leads", async (ILeadRepository leads, CancellationToken cancellationToken) =>
    Results.Ok(await leads.GetAllAsync(cancellationToken)))
    .RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));

app.MapPost("/api/admin/partners", async (
    PartnerCreateRequest request,
    IAuthService authService,
    CancellationToken cancellationToken) =>
{
    try
    {
        var partner = await authService.CreatePartnerAsync(request, cancellationToken);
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
}).RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));

app.MapPut("/api/admin/centers/{centerId}/owner", async (
    string centerId,
    AssignCenterOwnerRequest request,
    AdminService adminService,
    CancellationToken cancellationToken) =>
{
    try
    {
        await adminService.AssignCenterOwnerAsync(centerId, request.PartnerId, cancellationToken);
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
}).RequireAuthorization(policy => policy.RequireRole("SuperAdmin"));

app.MapRoleManagementEndpoints();
app.MapCenterPortalEndpoints();
app.MapAccountRequestEndpoints();

app.Run();

static void SetAuthCookie(HttpContext context, string token, bool isDevelopment, int lifetimeMinutes)
{
    context.Response.Cookies.Append(AuthCookieName, token, new CookieOptions
    {
        HttpOnly = true,
        Secure = !isDevelopment,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = TimeSpan.FromMinutes(lifetimeMinutes)
    });
}

public partial class Program;
