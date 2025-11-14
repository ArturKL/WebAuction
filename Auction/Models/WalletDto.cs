namespace Auction.Models;

public record WalletDto
{
    public decimal Balance { get; init; }
    public IEnumerable<BalanceTransactionDto> RecentTransactions { get; init; }
}

public record BalanceTransactionDto
{
    public int Id { get; init; }
    public decimal Amount { get; init; }
    public decimal RunningBalance { get; init; }
    public string Type { get; init; }
    public string? Status { get; init; }
    public int? RelatedBid { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? Note { get; init; }
}