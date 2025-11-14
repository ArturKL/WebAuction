namespace Auction.Database;

public record BidRow
{
    public int Id { get; init; }
    public int ListingId { get; init; }
    public int BidderId { get; init; }
    public string? BidderName { get; init; }
    public int? PreviousBidderId { get; init; }
    public decimal Amount { get; init; }
    public DateTime BidTime { get; init; }
}

public interface IBidRepository
{
    Task<BidRow> PlaceBidAsync(int listingId, int bidderId, decimal amount, CancellationToken ct);
    Task<IEnumerable<BidRow>> GetBidsForListingAsync(int listingId, CancellationToken ct);
    Task<BidRow?> GetHighestBidAsync(int listingId, CancellationToken ct);
}