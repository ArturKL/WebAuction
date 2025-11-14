using Auction.Core;
using Auction.Database;
using Auction.Exceptions;
using Auction.Models;

namespace Auction.Controllers;

public class BidController(IBidRepository bids, IListingRepository listings, IWatchlistRepository watchlist, ILongPollingHub hub) : BaseController
{
    [HttpPost("/api/listings/{listingId}/bids")]
    [Authorize(Required = AuthTokenKind.Jwt)]
    public async Task<IActionResult> PlaceBid(int listingId, PlaceBidRequest dto)
    {
        var userId = HttpContext.AuthUser!.Id;

        try
        {
            var listing = await listings.GetByIdAsync(listingId, HttpContext.RequestAborted);
            if (listing == null)
            {
                return NotFound($"Listing {listingId} not found");
            }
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

            // Notify the listing owner
            hub.Publish($"user:{listing.SellerId}", new
            {
                type = "notification",
                listing = listing,
                content = $"New bid of ${dto.Amount:F2} placed on your listing {listing.Title}"
            });

            // Notify the previous highest bidder if needed
            if (result.PreviousBidderId is { } prev && prev != listing.SellerId)
            {
                hub.Publish($"user:{prev}", new
                {
                    type = "notification",
                    listing = listing,
                    content = $"You were outbid on listing {listing.Title}"
                });
            }

            // Notify users who have this listing in their watchlist (but not the bidder, owner, or previous bidder)
            var watchlistUserIds = await watchlist.GetWatchlistUserIdsAsync(listingId, HttpContext.RequestAborted);
            foreach (var watchlistUserId in watchlistUserIds)
            {
                if (watchlistUserId != userId && watchlistUserId != listing.SellerId && watchlistUserId != result.PreviousBidderId)
                {
                    hub.Publish($"user:{watchlistUserId}", new
                    {
                        type = "notification",
                        listing = listing,
                        content = $"New bid of ${dto.Amount:F2} placed on {listing.Title} (in your watchlist)"
                    });
                }
            }

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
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