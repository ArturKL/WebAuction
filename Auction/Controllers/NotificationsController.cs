using Auction.Core;
using Auction.Database;

namespace Auction.Controllers;

[Authorize(Required = AuthTokenKind.Jwt)]
public class NotificationsController : BaseController
{
    private readonly INotificationRepository _notifications;
    public NotificationsController(INotificationRepository notifications) => _notifications = notifications;

    [HttpGet("/api/users/me/notifications")]
    public async Task<IActionResult> GetNotifications()
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        var items = await _notifications.GetForUserAsync(user.Id, HttpContext.RequestAborted);
        return Ok(items);
    }

    [HttpPatch("/api/users/me/notifications/{id}")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        await _notifications.MarkReadAsync(user.Id, id, HttpContext.RequestAborted);
        return NoContent();
    }
}