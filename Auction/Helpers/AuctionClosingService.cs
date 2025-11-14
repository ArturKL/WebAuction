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
                var hub = scope.ServiceProvider.GetRequiredService<ILongPollingHub>();

                var expired = await listings.GetExpiredActiveListingsAsync(ct);

                foreach (var listing in expired)
                {
                    await CloseListing(listing, bids, listings, hub, ct);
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
        ILongPollingHub hub,
        CancellationToken ct)
    {
        var highest = await bids.GetHighestBidAsync(listing.Id, ct);

        await listings.CloseListingAsync(listing.Id, highest?.BidderId, ct);

        hub.Publish($"listing:{listing.Id}", new {
            type = "listing_closed",
            listingId = listing.Id,
            winnerId = highest?.BidderId,
            amount = highest?.Amount
        });

        if (highest != null)
        {
            hub.Publish($"user:{highest.BidderId}", new {
                type = "winner_notification",
                listing
            });
        }
    }
}