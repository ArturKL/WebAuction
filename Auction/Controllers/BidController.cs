using Auction.Core;
using Auction.Database;
using Auction.Exceptions;
using Auction.Models;

namespace Auction.Controllers;

public class BidController(IBidRepository bids, ILongPollingHub hub) : BaseController
{
    [HttpPost("/api/listings/{listingId}/bids")]
    [Authorize(Required = AuthTokenKind.Jwt)]
    public async Task<IActionResult> PlaceBid(int listingId, PlaceBidRequest dto)
    {
        var userId = HttpContext.AuthUser!.Id;

        try
        {
            var result = await bids.PlaceBidAsync(listingId, userId, dto.Amount, HttpContext.RequestAborted);

            // Broadcast to everyone watching the listing
            hub.Publish($"listing:{listingId}", new
            {
                type = "bid_update",
                listingId,
                bidderId = userId,
                amount = dto.Amount,
                timestamp = DateTime.UtcNow
            });

            // Notify the previous highest bidder if needed
            if (result.PreviousBidderId is { } prev)
            {
                hub.Publish($"user:{prev}", new
                {
                    type = "notification",
                    content = $"You were outbid on listing #{listingId}"
                });
            }

            return Ok(result);
        }
        catch (RepositoryConflictException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpGet("/api/listings/{listingId}/bids")]
    public async Task<IActionResult> GetBids(int listingId)
    {
        var rows = await bids.GetBidsForListingAsync(listingId, HttpContext.RequestAborted);
        return Ok(rows);
    }
}