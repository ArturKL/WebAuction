namespace Auction.Database;

public interface IWatchlistRepository
{
    Task<IEnumerable<ListingRow>> GetWatchlistAsync(int userId, CancellationToken ct);
    Task AddAsync(int userId, int listingId, CancellationToken ct);
    Task RemoveAsync(int userId, int listingId, CancellationToken ct);
    Task<IEnumerable<int>> GetWatchlistUserIdsAsync(int listingId, CancellationToken ct);
}