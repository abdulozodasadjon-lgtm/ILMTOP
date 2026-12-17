namespace ILMTOP.Application.Interfaces;

public abstract record Notification;

/// <summary>Новая заявка: владельцу центра уходит сообщение в Telegram.</summary>
public sealed record NewLeadNotification(Guid LeadId) : Notification;

/// <summary>Центр изменил статус заявки: родителю уходит SMS.</summary>
public sealed record LeadStatusChangedNotification(Guid LeadId) : Notification;

/// <summary>
/// Очередь уведомлений. Отправка идёт в фоне, поэтому медленный или недоступный Telegram/SMS-шлюз
/// не задерживает и не ломает запрос пользователя.
/// </summary>
public interface INotificationQueue
{
    void Enqueue(Notification notification);
}
