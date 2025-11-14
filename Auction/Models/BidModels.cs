namespace Auction.Models;

public record PlaceBidRequest
{
    public decimal Amount { get; init; }
}