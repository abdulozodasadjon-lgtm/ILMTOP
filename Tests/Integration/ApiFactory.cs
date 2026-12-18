using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using ILMTOP.Infrastructure.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace ILMTOP.Tests.Integration;

/// <summary>
/// Поднимает настоящий API поверх отдельной временной базы PostgreSQL.
/// Адрес сервера берётся из ILMTOP_TEST_POSTGRES (по умолчанию — локальный docker compose на 5433).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminPhone = "+992900000001";
    public const string AdminPassword = "Integration-Admin-1";

    private readonly string _databaseName = $"ilmtop_test_{Guid.NewGuid():N}";
    private readonly string _serverConnectionString =
        Environment.GetEnvironmentVariable("ILMTOP_TEST_POSTGRES")
        ?? "Host=localhost;Port=5433;Username=ilmtop;Password=local-db-password";

    public RecordingTelegramSender Telegram { get; } = new();
    public RecordingSmsSender Sms { get; } = new();

    public string UploadsPath { get; } = Path.Combine(Path.GetTempPath(), $"ilmtop-uploads-{Guid.NewGuid():N}");

    private string DatabaseConnectionString =>
        new NpgsqlConnectionStringBuilder(_serverConnectionString) { Database = _databaseName }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", DatabaseConnectionString);
        builder.UseSetting("Jwt:Key", "integration-tests-signing-key-with-more-than-32-bytes");
        builder.UseSetting("SeedAdmin:Phone", AdminPhone);
        builder.UseSetting("SeedAdmin:Password", AdminPassword);
        builder.UseSetting("SeedAdmin:Role", "SuperAdmin");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "10000");
        builder.UseSetting("RateLimiting:WritePermitLimit", "10000");
        builder.UseSetting("Uploads:Path", UploadsPath);
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ITelegramSender>();
            services.AddSingleton<ITelegramSender>(Telegram);
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(Sms);
        });
    }

    public async Task InitializeAsync()
    {
        await using var connection = new NpgsqlConnection(_serverConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{_databaseName}\"", connection);
        await command.ExecuteNonQueryAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(_serverConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
        if (Directory.Exists(UploadsPath))
            Directory.Delete(UploadsPath, recursive: true);
    }

    /// <summary>Клиент с собственными cookie — отдельный «браузер» для каждого пользователя.</summary>
    public HttpClient NewClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

    public async Task<HttpClient> LoginAsync(string phone, string password)
    {
        var client = NewClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { phone, password });
        response.EnsureSuccessStatusCode();
        return client;
    }

    public Task<HttpClient> LoginAsAdminAsync() => LoginAsync(AdminPhone, AdminPassword);

    private static int _phoneCounter = 1000;

    public static string NextPhone() => $"+99293{Interlocked.Increment(ref _phoneCounter):D7}";

    public async Task<(HttpClient Client, Guid Id, string Phone)> RegisterAsync(string role, string? name = null)
    {
        var client = NewClient();
        var phone = NextPhone();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { fullName = name ?? $"{role} тест", phone, password = "Test-Password-1", role });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<IdResponse>();
        return (client, body!.Id, phone);
    }

    private sealed record IdResponse(Guid Id);
}

public sealed class RecordingTelegramSender : ITelegramSender
{
    public System.Collections.Concurrent.ConcurrentQueue<(string ChatId, string Text)> Messages { get; } = new();
    public bool IsConfigured => true;

    public Task SendAsync(string chatId, string text, CancellationToken cancellationToken)
    {
        Messages.Enqueue((chatId, text));
        return Task.CompletedTask;
    }
}

public sealed class RecordingSmsSender : ISmsSender
{
    public System.Collections.Concurrent.ConcurrentQueue<(string Phone, string Text)> Messages { get; } = new();

    public Task SendAsync(string phone, string text, CancellationToken cancellationToken)
    {
        Messages.Enqueue((phone, text));
        return Task.CompletedTask;
    }
}
