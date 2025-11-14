namespace Auction.Database;

public interface INotificationRepository
{
    Task<IEnumerable<NotificationRow>> GetForUserAsync(int userId, CancellationToken ct);
    Task MarkReadAsync(int userId, int notificationId, CancellationToken ct);
}

public record NotificationRow
{
    // TODO: Implement
}