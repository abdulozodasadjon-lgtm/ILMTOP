using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure;
using ILMTOP.Infrastructure.Persistence;
using ILMTOP.Infrastructure.Services;
using ILMTOP.WebAPI;
using ILMTOP.WebAPI.Endpoints;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Serilog;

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

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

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
builder.Services.AddSingleton(new AuthCookieSettings(Secure: !isDevelopment, LifetimeMinutes: accessTokenMinutes));
var uploadsPath = Path.GetFullPath(builder.Configuration["Uploads:Path"] ?? Path.Combine(builder.Environment.ContentRootPath, "uploads"));
Directory.CreateDirectory(uploadsPath);
builder.Services.AddSingleton(new UploadOptions { RootPath = uploadsPath });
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
                    context.Token = context.Request.Cookies[AuthCookieSettings.Name];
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
                    context.Request.Cookies.ContainsKey(AuthCookieSettings.Name) &&
                    token.ValidTo - DateTime.UtcNow < TimeSpan.FromMinutes(accessTokenMinutes / 2.0))
                {
                    var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
                    var cookie = context.HttpContext.RequestServices.GetRequiredService<AuthCookieSettings>();
                    cookie.Append(context.HttpContext, authService.CreateAccessToken(account));
                }
            }
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseSerilogRequestLogging(options =>
{
    // Статика и health-check каждые 5 секунд только засоряют лог.
    options.GetLevel = (context, _, exception) =>
        exception is not null || context.Response.StatusCode >= 500 ? Serilog.Events.LogEventLevel.Error
        : context.Request.Path.StartsWithSegments("/api") && !context.Request.Path.StartsWithSegments("/api/health")
            ? Serilog.Events.LogEventLevel.Information
            : Serilog.Events.LogEventLevel.Debug;
});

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
        "script-src 'self'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data: blob: https:; " +
        "connect-src 'self'; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    await next();
});

// Старые адреса страниц (/catalog.html, /center.html?id=…) ведут на адреса React-приложения.
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    if (context.Request.Method == HttpMethods.Get &&
        LegacyPages.TryGetNewPath(path, context.Request.Query, out var newPath))
    {
        context.Response.Redirect(newPath, permanent: true);
        return;
    }
    await next();
});

app.UseDefaultFiles();
// Фронтенд собирается Vite в wwwroot (см. папку frontend). Файлы в /assets имеют хэш в имени,
// поэтому их можно кэшировать навсегда; index.html браузер перепроверяет при каждом открытии.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        var headers = context.Context.Response.Headers;
        if (context.Context.Request.Path.StartsWithSegments("/assets"))
            headers.CacheControl = "public, max-age=31536000, immutable";
        else
            headers.CacheControl = "no-cache";
    }
});
// Загруженные фото центров лежат вне wwwroot, чтобы их можно было вынести на отдельный диск/volume.
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads",
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "public, max-age=604800"
});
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

app.MapCatalogEndpoints();
app.MapAuthEndpoints();
app.MapLeadEndpoints();
app.MapCenterPortalEndpoints();
app.MapAccountRequestEndpoints();
app.MapUserAdministrationEndpoints();
app.MapControlPanelEndpoints();

// Неизвестный адрес API — честный 404, а не страница сайта.
app.MapFallback("/api/{**path}", () => Results.NotFound(new { message = "Метод API не найден" }));
// Все остальные адреса (/catalog, /center/abc, /dashboard…) открывает React-приложение.
app.MapFallbackToFile("index.html", new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
});

app.Run();

public partial class Program;
