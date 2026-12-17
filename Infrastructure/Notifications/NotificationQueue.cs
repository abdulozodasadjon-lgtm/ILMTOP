using System.Threading.Channels;
using ILMTOP.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace ILMTOP.Infrastructure.Notifications;

public sealed class NotificationQueue(ILogger<NotificationQueue> logger) : INotificationQueue
{
    private readonly Channel<Notification> _channel = Channel.CreateBounded<Notification>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public ChannelReader<Notification> Reader => _channel.Reader;

    public void Enqueue(Notification notification)
    {
        if (!_channel.Writer.TryWrite(notification))
            logger.LogWarning("Notification queue is full, dropped {Notification}", notification);
    }
}
