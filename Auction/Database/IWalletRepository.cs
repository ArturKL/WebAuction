using Auction.Models;
using Npgsql;

namespace Auction.Database;

public interface IWalletRepository
{
    Task<WalletDto> GetWalletAsync(int userId, CancellationToken ct);
    Task DepositAsync(int userId, decimal amount, string? note, CancellationToken ct);
    Task WithdrawAsync(int userId, decimal amount, string? note, CancellationToken ct);
}