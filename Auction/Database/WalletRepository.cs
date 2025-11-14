using Auction.Models;
using Npgsql;

namespace Auction.Database;

public sealed class WalletRepository : IWalletRepository
{
    private readonly NpgsqlDataSource _ds;
    public WalletRepository(NpgsqlDataSource ds) => _ds = ds;

    public async Task<WalletDto> GetWalletAsync(int userId, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);

        // Get balance
        const string sqlBalance = @"SELECT balance FROM users WHERE id = @id";
        await using var cmdBalance = new NpgsqlCommand(sqlBalance, conn);
        cmdBalance.Parameters.AddWithValue("id", userId);
        var balanceObj = await cmdBalance.ExecuteScalarAsync(ct);
        var balance = balanceObj == DBNull.Value ? 0m : (decimal)balanceObj;

        // Get recent transactions
        const string sqlTx = @"
            SELECT id, amount, running_balance, type, status, related_bid, created_at, note
            FROM balance_transactions
            WHERE user_id = @id
            ORDER BY created_at DESC
            LIMIT 50
        ";
        await using var cmdTx = new NpgsqlCommand(sqlTx, conn);
        cmdTx.Parameters.AddWithValue("id", userId);

        var transactions = new List<BalanceTransactionDto>();
        await using var rdr = await cmdTx.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
        {
            transactions.Add(new BalanceTransactionDto
            {
                Id = rdr.GetInt32(0),
                Amount = rdr.GetDecimal(1),
                RunningBalance = rdr.GetDecimal(2),
                Type = rdr.GetString(3),
                Status = rdr.IsDBNull(4) ? null : rdr.GetString(4),
                RelatedBid = rdr.IsDBNull(5) ? null : rdr.GetInt32(5),
                CreatedAt = rdr.GetDateTime(6),
                Note = rdr.IsDBNull(7) ? null : rdr.GetString(7)
            });
        }

        return new WalletDto
        {
            Balance = balance,
            RecentTransactions = transactions
        };
    }

    public async Task DepositAsync(int userId, decimal amount, string? note, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        const string selBalance = @"SELECT balance FROM users WHERE id = @uid FOR UPDATE";
        await using var selCmd = new NpgsqlCommand(selBalance, conn, tx);
        selCmd.Parameters.AddWithValue("uid", userId);
        var cur = await selCmd.ExecuteScalarAsync(ct);
        if (cur == null)
        {
            throw new InvalidOperationException("User not found");
        }

        var balance = (decimal)cur;
        var newBalance = balance + amount;

        // Update user balance
        const string updUser = @"UPDATE users SET balance = @rb WHERE id = @uid";
        await using var updCmd = new NpgsqlCommand(updUser, conn, tx);
        updCmd.Parameters.AddWithValue("rb", newBalance);
        updCmd.Parameters.AddWithValue("uid", userId);
        await updCmd.ExecuteNonQueryAsync(ct);

        // Insert transaction
        const string insTx = @"
            INSERT INTO balance_transactions 
                (user_id, amount, running_balance, type, status, created_at, note)
            VALUES (@uid, @amt, @rb, 'deposit', 'completed', now(), @note)
        ";
        await using var insCmd = new NpgsqlCommand(insTx, conn, tx);
        insCmd.Parameters.AddWithValue("uid", userId);
        insCmd.Parameters.AddWithValue("amt", amount);
        insCmd.Parameters.AddWithValue("rb", newBalance);
        insCmd.Parameters.AddWithValue("note", note ?? string.Empty);
        await insCmd.ExecuteNonQueryAsync(ct);

        await tx.CommitAsync(ct);
    }

    public async Task WithdrawAsync(int userId, decimal amount, string? note, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        const string selBalance = @"SELECT balance FROM users WHERE id = @uid FOR UPDATE";
        await using var selCmd = new NpgsqlCommand(selBalance, conn, tx);
        selCmd.Parameters.AddWithValue("uid", userId);
        var cur = await selCmd.ExecuteScalarAsync(ct);
        if (cur == null)
        {
            throw new InvalidOperationException("User not found");
        }

        var balance = (decimal)cur;
        if (balance < amount)
        {
            throw new InvalidOperationException("Insufficient funds");
        }

        var newBalance = balance - amount;

        const string updUser = @"UPDATE users SET balance = @rb WHERE id = @uid";
        await using var updCmd = new NpgsqlCommand(updUser, conn, tx);
        updCmd.Parameters.AddWithValue("rb", newBalance);
        updCmd.Parameters.AddWithValue("uid", userId);
        await updCmd.ExecuteNonQueryAsync(ct);

        const string insTx = @"
            INSERT INTO balance_transactions
                (user_id, amount, running_balance, type, status, created_at, note)
            VALUES (@uid, @amt, @rb, 'withdrawal', 'completed', now(), @note)
        ";
        await using var insCmd = new NpgsqlCommand(insTx, conn, tx);
        insCmd.Parameters.AddWithValue("uid", userId);
        insCmd.Parameters.AddWithValue("amt", -amount);
        insCmd.Parameters.AddWithValue("rb", newBalance);
        insCmd.Parameters.AddWithValue("note", note ?? string.Empty);
        await insCmd.ExecuteNonQueryAsync(ct);

        await tx.CommitAsync(ct);
    }
}