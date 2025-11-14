using Auction.Core;
using Auction.Database;

namespace Auction.Controllers;

[Authorize(Required = AuthTokenKind.Jwt)]
public class WatchlistController(IWatchlistRepository watch) : BaseController
{
    [HttpGet("/api/users/me/watchlist")]
    public async Task<IActionResult> MyWatchlist()
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        var list = await watch.GetWatchlistAsync(user.Id, HttpContext.RequestAborted);
        return Ok(list);
    }

    [HttpPost("/api/watchlist/{listingId}")]
    public async Task<IActionResult> AddToWatchlist(int listingId)
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        await watch.AddAsync(user.Id, listingId, HttpContext.RequestAborted);
        return Created();
    }

    [HttpDelete("/api/watchlist/{listingId}")]
    public async Task<IActionResult> RemoveFromWatchlist(int listingId)
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        await watch.RemoveAsync(user.Id, listingId, HttpContext.RequestAborted);
        return NoContent();
    }
}