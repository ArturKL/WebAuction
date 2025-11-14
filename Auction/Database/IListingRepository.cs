using Auction.Models;

namespace Auction.Database;

public record ListingRow
{
    public int Id { get; init; }
    public int SellerId { get; init; }
    public string Title { get; init; }
    public string Description { get; set; }
    public decimal? CurrentPrice { get; init; }
    public decimal StartingPrice { get; init; }
    public DateTime EndTime { get; init; }
    public string Status { get; init; }
}

public interface IListingRepository
{
    Task<IEnumerable<ListingRow>> ListAsync(ListingFilter filter, CancellationToken ct);
    Task<ListingRow?> GetByIdAsync(int id, CancellationToken ct);
    Task<ListingRow> CreateAsync(ListingCreate create, CancellationToken ct);
    Task UpdateAsync(int id, ListingUpdate update, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
    Task<IEnumerable<ListingRow>> GetExpiredActiveListingsAsync(CancellationToken ct);
    Task CloseListingAsync(int listingId, int? winnerUserId, decimal? winningAmount, CancellationToken ct);
}