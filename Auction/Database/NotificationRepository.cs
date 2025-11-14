namespace Auction.Database;

public class NotificationRepository : INotificationRepository
{
    public Task<IEnumerable<NotificationRow>> GetForUserAsync(int userId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public Task MarkReadAsync(int userId, int notificationId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}