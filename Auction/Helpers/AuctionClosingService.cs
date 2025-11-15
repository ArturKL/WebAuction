using Auction.Core;
using Auction.Database;
using DIContainer;
using Microsoft.Extensions.DependencyInjection;

namespace Auction.Helpers;

public class AuctionClosingService : BackgroundService
{
    private readonly IServiceProvider _sp;

    public AuctionClosingService(IServiceProvider sp)
    {
        _sp = sp;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        Console.WriteLine("AuctionClosingService started");

        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = _sp.CreateScope();
                var listings = scope.ServiceProvider.GetRequiredService<IListingRepository>();
                var bids = scope.ServiceProvider.GetRequiredService<IBidRepository>();
                var watchlist = scope.ServiceProvider.GetRequiredService<IWatchlistRepository>();
                var hub = scope.ServiceProvider.GetRequiredService<ILongPollingHub>();

                var expired = await listings.GetExpiredActiveListingsAsync(ct);

                foreach (var listing in expired)
                {
                    await CloseListing(listing, bids, listings, watchlist, hub, ct);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuctionClosingService ERROR] {ex}");
            }

            await Task.Delay(5000, ct);
        }
    }

    private static async Task CloseListing(
        ListingRow listing,
        IBidRepository bids,
        IListingRepository listings,
        IWatchlistRepository watchlist,
        ILongPollingHub hub,
        CancellationToken ct)
    {
        var highest = await bids.GetHighestBidAsync(listing.Id, ct);

        await listings.CloseListingAsync(listing.Id, highest?.BidderId, highest?.Amount, ct);

        hub.Publish($"listing:{listing.Id}", new {
            type = "listing_closed",
            listingId = listing.Id,
            winnerId = highest?.BidderId,
            amount = highest?.Amount
        });

        // Notify seller
        hub.Publish($"user:{listing.SellerId}", new {
            type = "notification",
            listing = listing,
            content = highest != null 
                ? $"Your listing '{listing.Title}' sold for ${highest.Amount:F2}"
                : $"Your listing '{listing.Title}' ended with no bids"
        });

        // Notify winner
        if (highest != null)
        {
            hub.Publish($"user:{highest.BidderId}", new {
                type = "notification",
                listing = listing,
                content = $"Congratulations! You won the auction for '{listing.Title}' with a bid of ${highest.Amount:F2}"
            });
        }
        
        var watchlistUserIds = await watchlist.GetWatchlistUserIdsAsync(listing.Id, ct);
        foreach (var watchlistUserId in watchlistUserIds)
        {
            if (watchlistUserId != highest?.BidderId && watchlistUserId != listing.SellerId)
            {
                hub.Publish($"user:{watchlistUserId}", new
                {
                    type = "notification",
                    listing = listing,
                    content = $"Listing {listing.Title} closed (in your watchlist)"
                });
            }
        }
    }
}