namespace Auction.Database;

public class WatchlistRepository : IWatchlistRepository
{
    public Task<IEnumerable<ListingRow>> GetWatchlistAsync(int userId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public Task AddAsync(int userId, int listingId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public Task RemoveAsync(int userId, int listingId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}