using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using ILMTOP.Infrastructure.Notifications;
using ILMTOP.Infrastructure.Persistence;
using ILMTOP.Infrastructure.Repositories;
using ILMTOP.Infrastructure.Security;
using ILMTOP.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ILMTOP.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, postgres => postgres.EnableRetryOnFailure()));

        services.AddSingleton(new JwtSettings
        {
            Issuer = configuration["Jwt:Issuer"] ?? "ILMTOP",
            Audience = configuration["Jwt:Audience"] ?? "ILMTOP",
            Key = configuration["Jwt:Key"] ?? string.Empty,
            AccessTokenMinutes = int.TryParse(configuration["Jwt:AccessTokenMinutes"], out var minutes) ? minutes : 60
        });

        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<ICenterOwnerRepository, CenterOwnerRepository>();
        services.AddScoped<ILeadRepository, LeadRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<AdminService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<LeadService>();

        services.AddScoped<ICenterPortalService, CenterPortalService>();
        services.AddScoped<IAccountRequestService, AccountRequestService>();
        services.AddScoped<IUserAdministrationService, UserAdministrationService>();
        services.AddScoped<ILeadWorkflowService, LeadWorkflowService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IControlPanelService, ControlPanelService>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ICenterMediaService, CenterMediaService>();

        services.AddSingleton(new NotificationOptions
        {
            TelegramBotToken = configuration["Notifications:TelegramBotToken"]
        });
        services.AddSingleton<NotificationQueue>();
        services.AddSingleton<INotificationQueue>(provider => provider.GetRequiredService<NotificationQueue>());
        services.AddHttpClient<ITelegramSender, TelegramBotSender>(client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<ISmsSender, LoggingSmsSender>();
        services.AddHostedService<NotificationDispatcher>();

        return services;
    }
}
