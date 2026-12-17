using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using ILMTOP.Infrastructure.Persistence;
using ILMTOP.Infrastructure.Repositories;
using ILMTOP.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

        return services;
    }
}
