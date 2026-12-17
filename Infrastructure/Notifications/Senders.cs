using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace ILMTOP.Infrastructure.Notifications;

public sealed class NotificationOptions
{
    /// <summary>Токен бота от @BotFather. Пусто — Telegram-уведомления выключены.</summary>
    public string? TelegramBotToken { get; init; }
}

public interface ITelegramSender
{
    bool IsConfigured { get; }
    Task SendAsync(string chatId, string text, CancellationToken cancellationToken);
}

public interface ISmsSender
{
    Task SendAsync(string phone, string text, CancellationToken cancellationToken);
}

public sealed class TelegramBotSender(HttpClient httpClient, NotificationOptions options) : ITelegramSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.TelegramBotToken);

    public async Task SendAsync(string chatId, string text, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            return;
        using var response = await httpClient.PostAsJsonAsync(
            $"https://api.telegram.org/bot{options.TelegramBotToken}/sendMessage",
            new { chat_id = chatId, text, disable_web_page_preview = true },
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}

/// <summary>
/// Заглушка SMS-шлюза: пишет сообщение в лог. Чтобы отправлять настоящие SMS, достаточно
/// реализовать ISmsSender для выбранного провайдера и зарегистрировать его вместо этой.
/// </summary>
public sealed class LoggingSmsSender(ILogger<LoggingSmsSender> logger) : ISmsSender
{
    public Task SendAsync(string phone, string text, CancellationToken cancellationToken)
    {
        logger.LogInformation("SMS to {PhoneTail}: {Text}", phone[^4..], text);
        return Task.CompletedTask;
    }
}
