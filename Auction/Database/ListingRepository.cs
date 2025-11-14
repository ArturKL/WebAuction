using Auction.Models;
using Npgsql;
using System.Text;

namespace Auction.Database;

public class ListingRepository : IListingRepository
{
    private readonly NpgsqlDataSource _ds;

    public ListingRepository(NpgsqlDataSource ds)
    {
        _ds = ds;
    }

    public async Task<IEnumerable<ListingRow>> ListAsync(ListingFilter filter, CancellationToken ct)
    {
        var sql = new StringBuilder(@"SELECT id, seller_id, title, description, get_current_price(id), starting_price, end_time, status 
                                      FROM listings WHERE 1=1");
        var parameters = new List<NpgsqlParameter>();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            sql.Append(" AND (title ILIKE @search OR description ILIKE @search)");
            parameters.Add(new NpgsqlParameter("search", $"%{filter.Search}%"));
        }

        if (filter.SellerId.HasValue)
        {
            sql.Append(" AND seller_id=@sellerId");
            parameters.Add(new NpgsqlParameter("sellerId", filter.SellerId.Value));
        }

        if (!filter.IncludeEnded)
        {
            sql.Append(" AND end_time > NOW()");
        }

        // if (!string.IsNullOrEmpty(filter.Status))
        // {
        //     sql.Append(" AND status=@status");
        //     parameters.Add(new NpgsqlParameter("status", filter.Status));
        // }

        if (filter.MinPrice.HasValue)
        {
            sql.Append(" AND get_current_price(id) >= @minPrice");
            parameters.Add(new NpgsqlParameter("minPrice", filter.MinPrice.Value));
        }

        if (filter.MaxPrice.HasValue)
        {
            sql.Append(" AND get_current_price(id) <= @maxPrice");
            parameters.Add(new NpgsqlParameter("maxPrice", filter.MaxPrice.Value));
        }

        // Sorting
        switch (filter.SortBy?.ToLowerInvariant())
        {
            case "price_asc":
                sql.Append(" ORDER BY get_current_price(id) ASC, created_at DESC");
                break;
            case "price_desc":
                sql.Append(" ORDER BY get_current_price(id) DESC, created_at DESC");
                break;
            case "ending_soon":
                sql.Append(" ORDER BY end_time ASC, created_at DESC");
                break;
            case "newest":
            default:
                sql.Append(" ORDER BY created_at DESC");
                break;
        }

        // Pagination
        sql.Append(" OFFSET @offset LIMIT @limit");
        parameters.Add(new NpgsqlParameter("offset", (filter.Page - 1) * filter.PageSize));
        parameters.Add(new NpgsqlParameter("limit", filter.PageSize));

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql.ToString(), conn);
        cmd.Parameters.AddRange(parameters.ToArray());

        var results = new List<ListingRow>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            results.Add(new ListingRow
            {
                Id = rd.GetInt32(0),
                SellerId = rd.GetInt32(1),
                Title = rd.GetString(2),
                Description = rd.GetString(3),
                CurrentPrice = rd.IsDBNull(4) ? null : rd.GetDecimal(4),
                StartingPrice = rd.GetDecimal(5),
                EndTime = rd.GetDateTime(6),
                Status = rd.GetString(7)
            });
        }

        return results;
    }

    public async Task<ListingRow?> GetByIdAsync(int id, CancellationToken ct)
    {
        const string sql = @"SELECT id, seller_id, title, description, get_current_price(id), starting_price, end_time, status 
                             FROM listings WHERE id = @id";
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var rd = await cmd.ExecuteReaderAsync(ct);
        if (!await rd.ReadAsync(ct))
        {
            return null;
        }

        return new ListingRow
        {
            Id = rd.GetInt32(0),
            SellerId = rd.GetInt32(1),
            Title = rd.GetString(2),
            Description = rd.GetString(3),
            CurrentPrice = rd.IsDBNull(4) ? null : rd.GetDecimal(4),
            StartingPrice = rd.GetDecimal(5),
            EndTime = rd.GetDateTime(6),
            Status = rd.GetString(7)
        };
    }

    public async Task<ListingRow> CreateAsync(ListingCreate create, CancellationToken ct)
    {
        const string sql = @"INSERT INTO listings 
            (seller_id, title, description, starting_price, end_time, status)
            VALUES (@sellerId, @title, @description, @price, @end, 'active')
            RETURNING id, seller_id, title, description, get_current_price(id), starting_price, end_time, status";
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sellerId", create.SellerId);
        cmd.Parameters.AddWithValue("title", create.Title);
        cmd.Parameters.AddWithValue("description", create.Description);
        cmd.Parameters.AddWithValue("price", create.StartingPrice);
        cmd.Parameters.AddWithValue("end", create.EndTime);

        await using var rd = await cmd.ExecuteReaderAsync(ct);
        if (!await rd.ReadAsync(ct))
        {
            throw new InvalidOperationException("Failed to create listing");
        }

        return new ListingRow
        {
            Id = rd.GetInt32(0),
            SellerId = rd.GetInt32(1),
            Title = rd.GetString(2),
            Description = rd.GetString(3),
            CurrentPrice = rd.IsDBNull(4) ? null : rd.GetDecimal(4),
            StartingPrice = rd.GetDecimal(5),
            EndTime = rd.GetDateTime(6),
            Status = rd.GetString(7)
        };
    }

    public async Task UpdateAsync(int id, ListingUpdate update, CancellationToken ct)
    {
        var updates = new List<string>();
        var parameters = new List<NpgsqlParameter> { new("id", id) };

        if (!string.IsNullOrWhiteSpace(update.Title))
        {
            updates.Add("title=@title");
            parameters.Add(new NpgsqlParameter("title", update.Title));
        }

        if (!string.IsNullOrWhiteSpace(update.Description))
        {
            updates.Add("description=@desc");
            parameters.Add(new NpgsqlParameter("desc", update.Description));
        }

        if (updates.Count == 0)
        {
            return;
        }

        var sql = $"UPDATE listings SET {string.Join(',', updates)} WHERE id=@id";
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddRange(parameters.ToArray());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        const string sql = @"DELETE FROM listings WHERE id=@id";
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task CloseListingAsync(int listingId, int? winnerUserId, decimal? winningAmount, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        // Get seller ID first
        const string selectSql = @"
            SELECT seller_id 
            FROM listings 
            WHERE id = @id AND status = 'active'
            FOR UPDATE";
        
        await using var selCmd = new NpgsqlCommand(selectSql, conn, tx);
        selCmd.Parameters.AddWithValue("id", listingId);
        var sellerIdObj = await selCmd.ExecuteScalarAsync(ct);
        
        if (sellerIdObj == null)
        {
            await tx.RollbackAsync(ct);
            throw new InvalidOperationException($"Listing {listingId} cannot be closed (not active?).");
        }

        var sellerId = (int)sellerIdObj;

        // Update listing status
        const string updateSql = @"
            UPDATE listings 
            SET status = 'closed', 
                winner_id = @winnerId
            WHERE id = @id AND status = 'active'";
        
        await using var updCmd = new NpgsqlCommand(updateSql, conn, tx);
        updCmd.Parameters.AddWithValue("id", listingId);
        updCmd.Parameters.AddWithValue("winnerId", (object?)winnerUserId ?? DBNull.Value);
        await updCmd.ExecuteNonQueryAsync(ct);

        // Transfer money to seller if there's a winner
        if (winnerUserId.HasValue && winningAmount.HasValue && winningAmount.Value > 0)
        {
            // Get seller's current balance
            const string selBalance = @"SELECT balance FROM users WHERE id = @uid FOR UPDATE";
            await using var selBalanceCmd = new NpgsqlCommand(selBalance, conn, tx);
            selBalanceCmd.Parameters.AddWithValue("uid", sellerId);
            var balanceObj = await selBalanceCmd.ExecuteScalarAsync(ct);
            if (balanceObj == null)
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException("Seller not found");
            }

            var balance = (decimal)balanceObj;
            var newBalance = balance + winningAmount.Value;

            // Update seller balance
            const string updSeller = @"UPDATE users SET balance = @rb WHERE id = @uid";
            await using var updSellerCmd = new NpgsqlCommand(updSeller, conn, tx);
            updSellerCmd.Parameters.AddWithValue("rb", newBalance);
            updSellerCmd.Parameters.AddWithValue("uid", sellerId);
            await updSellerCmd.ExecuteNonQueryAsync(ct);

            // Record transaction for seller
            const string insTx = @"
                INSERT INTO balance_transactions
                    (user_id, amount, running_balance, type, status, created_at, note)
                VALUES (@uid, @amt, @rb, 'auction_sale', 'completed', now(), @note)";
            await using var insTxCmd = new NpgsqlCommand(insTx, conn, tx);
            insTxCmd.Parameters.AddWithValue("uid", sellerId);
            insTxCmd.Parameters.AddWithValue("amt", winningAmount.Value);
            insTxCmd.Parameters.AddWithValue("rb", newBalance);
            insTxCmd.Parameters.AddWithValue("note", $"Auction sale for listing {listingId}");
            await insTxCmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    public async Task<IEnumerable<ListingRow>> GetExpiredActiveListingsAsync(CancellationToken ct)
    {
        const string sql = @"
        SELECT id, seller_id, title, description, get_current_price(id), starting_price, end_time, status
        FROM listings
        WHERE status = 'active'
          AND end_time <= NOW()";

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);

        var list = new List<ListingRow>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);

        while (await rd.ReadAsync(ct))
        {
            list.Add(new ListingRow
            {
                Id = rd.GetInt32(0),
                SellerId = rd.GetInt32(1),
                Title = rd.GetString(2),
                Description = rd.GetString(3),
                CurrentPrice = rd.IsDBNull(4) ? null : rd.GetDecimal(4),
                StartingPrice = rd.GetDecimal(5),
                EndTime = rd.GetDateTime(6),
                Status = rd.GetString(7)
            });
        }

        return list;
    }
}