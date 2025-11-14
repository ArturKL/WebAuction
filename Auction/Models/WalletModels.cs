namespace Auction.Models;

public record DepositDto
{
    public decimal Amount { get; init; }
    public string? Note { get; init; }
}

public record WithdrawDto
{
    public decimal Amount { get; init; }
    public string? Note { get; init; }
}