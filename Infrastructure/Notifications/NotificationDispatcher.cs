using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ILMTOP.Infrastructure.Notifications;

public sealed class NotificationDispatcher(
    NotificationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<NotificationDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var notification in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await DispatchAsync(scope.ServiceProvider, notification, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // Уведомление — не критичная часть заявки: логируем и идём дальше.
                logger.LogWarning(exception, "Failed to deliver {Notification}", notification);
            }
        }
    }

    private static async Task DispatchAsync(IServiceProvider services, Notification notification, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<AppDbContext>();
        switch (notification)
        {
            case NewLeadNotification(var leadId):
            {
                var telegram = services.GetRequiredService<ITelegramSender>();
                if (!telegram.IsConfigured)
                    return;
                var data = await db.Leads.AsNoTracking()
                    .Where(lead => lead.Id == leadId)
                    .Join(db.Centers.AsNoTracking(), lead => lead.CenterId, center => center.Id, (lead, center) => new { lead, center })
                    .SingleOrDefaultAsync(cancellationToken);
                if (data?.center.TelegramChatId is not { } chatId)
                    return;
                var lines = new List<string>
                {
                    $"Новая заявка в «{data.center.Name}»",
                    $"Родитель: {data.lead.ParentName}, {data.lead.Phone}",
                    $"Возраст ребёнка: {data.lead.ChildAge}",
                };
                if (!string.IsNullOrWhiteSpace(data.lead.Course))
                    lines.Add($"Направление: {data.lead.Course}");
                if (!string.IsNullOrWhiteSpace(data.lead.Comment))
                    lines.Add($"Комментарий: {data.lead.Comment}");
                lines.Add($"Промокод: {data.lead.PromoCode}");
                await telegram.SendAsync(chatId, string.Join('\n', lines), cancellationToken);
                break;
            }
            case LeadStatusChangedNotification(var leadId):
            {
                var data = await db.Leads.AsNoTracking()
                    .Where(lead => lead.Id == leadId)
                    .Join(db.Centers.AsNoTracking(), lead => lead.CenterId, center => center.Id, (lead, center) => new { lead, centerName = center.Name })
                    .SingleOrDefaultAsync(cancellationToken);
                if (data is null)
                    return;
                var text = data.lead.Status switch
                {
                    LeadStatus.Confirmed => $"ILM: «{data.centerName}» подтвердил вашу заявку {data.lead.PromoCode}. Ждём вас на пробном уроке!",
                    LeadStatus.Visited => $"ILM: спасибо, что посетили «{data.centerName}». Оставьте отзыв о занятии на сайте.",
                    LeadStatus.NoAnswer => $"ILM: «{data.centerName}» не смог до вас дозвониться по заявке {data.lead.PromoCode}.",
                    LeadStatus.Rejected => $"ILM: «{data.centerName}» не может принять заявку {data.lead.PromoCode}. Посмотрите другие центры в каталоге.",
                    _ => null
                };
                if (text is not null)
                    await services.GetRequiredService<ISmsSender>().SendAsync(data.lead.Phone, text, cancellationToken);
                break;
            }
        }
    }
}
