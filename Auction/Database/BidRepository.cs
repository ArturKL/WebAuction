using Npgsql;

namespace Auction.Database;

public sealed class BidRepository : IBidRepository
{
    private readonly NpgsqlDataSource _ds;

    public BidRepository(NpgsqlDataSource ds)
    {
        _ds = ds;
    }
    
    public async Task<BidRow?> GetHighestBidAsync(int listingId, CancellationToken ct)
    {
        const string sql = @"
        SELECT id, bidder_id, amount, bid_time
        FROM bids
        WHERE listing_id = @lid
        ORDER BY amount DESC, id DESC
        LIMIT 1;
    ";
        await using var conn = await _ds.OpenConnectionAsync(ct);

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("lid", listingId);

        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        if (!await rdr.ReadAsync(ct))
        {
            await rdr.CloseAsync();
            return null; // no bids yet
        }

        var bid = new BidRow
        {
            Id = rdr.GetInt32(0),
            BidderId = rdr.GetInt32(1),
            Amount = rdr.GetDecimal(2),
            ListingId = listingId,
            BidTime = rdr.GetDateTime(3)
        };

        await rdr.CloseAsync();
        return bid;
    }

    public async Task<BidRow> PlaceBidAsync(int listingId, int bidderId, decimal amount, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var highest = await GetHighestBidAsync(listingId, ct);
        
        // 1. Lock listing
        const string selectListing = @"
        SELECT id, seller_id, starting_price, end_time, status
        FROM listings
        WHERE id = @id
        FOR UPDATE";

        await using (var selCmd = new NpgsqlCommand(selectListing, conn, tx))
        {
            selCmd.Parameters.AddWithValue("id", listingId);
            await using var rdr = await selCmd.ExecuteReaderAsync(ct);
            if (!await rdr.ReadAsync(ct))
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException("Listing not found");
            }

            var sellerId = rdr.GetInt32(1);
            var startingPrice = rdr.GetDecimal(2);
            var endTime = rdr.GetDateTime(3);
            var status = rdr.GetString(4);
            await rdr.CloseAsync();

            if (bidderId == sellerId)
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException("Seller cannot bid on their own listing");
            }

            if (status != "active")
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException("Listing is not active");
            }

            if (endTime <= DateTime.UtcNow)
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException("Auction ended");
            }

            // 2. Get current highest bid
            decimal currentPrice = highest?.Amount ?? startingPrice;

            decimal minNext = currentPrice;
            if (minNext != startingPrice)
            {
                minNext += 0.01m;
            }

            if (amount < minNext)
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException($"Bid must be at least {minNext}");
            }

            if (highest?.BidderId == bidderId)
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException($"User is already the highest bidder");
            }

            // 3. Refund previous highest bidder (if any)
            if (highest != null && highest.BidderId != bidderId)
            {
                await RefundBidAsync(conn, tx, highest.BidderId, highest.Amount,
                    "Outbid", highest.Id, ct);
            }

            // 4. Insert new bid
            const string insertBidSql = @"
            INSERT INTO bids (listing_id, bidder_id, amount)
            VALUES (@lid, @bidder, @amount)
            RETURNING id, bid_time;
        ";

            int newBidId;
            DateTime newBidTime;

            await using (var insertCmd = new NpgsqlCommand(insertBidSql, conn, tx))
            {
                insertCmd.Parameters.AddWithValue("lid", listingId);
                insertCmd.Parameters.AddWithValue("bidder", bidderId);
                insertCmd.Parameters.AddWithValue("amount", amount);

                await using var insertRdr = await insertCmd.ExecuteReaderAsync(ct);
                if (!await insertRdr.ReadAsync(ct))
                {
                    await tx.RollbackAsync(ct);
                    throw new InvalidOperationException("Failed to insert bid");
                }

                newBidId = insertRdr.GetInt32(0);
                newBidTime = insertRdr.GetDateTime(1);
                await insertRdr.CloseAsync();
            }

            // 5. Reserve funds for bidder
            var success = await ReserveForBidAsync(conn, tx, bidderId, amount, newBidId, ct);
            if (!success)
            {
                await tx.RollbackAsync(ct);
                throw new InvalidOperationException("Insufficient funds to place the bid");
            }

            // 6. Commit
            await tx.CommitAsync(ct);

            return new BidRow
            {
                Id = newBidId,
                ListingId = listingId,
                BidderId = bidderId,
                PreviousBidderId = highest?.BidderId,
                Amount = amount,
                BidTime = newBidTime
            };
        }
    }

    public async Task<IEnumerable<BidRow>> GetBidsForListingAsync(int listingId, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql =
            @"SELECT b.id, b.listing_id, b.bidder_id, u.name, b.amount, b.bid_time 
              FROM bids b
              INNER JOIN users u ON b.bidder_id = u.id
              WHERE b.listing_id = @lid 
              ORDER BY b.bid_time DESC";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("lid", listingId);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        var list = new List<BidRow>();
        while (await rd.ReadAsync(ct))
        {
            list.Add(new BidRow
            {
                Id = rd.GetInt32(0),
                ListingId = rd.GetInt32(1),
                BidderId = rd.GetInt32(2),
                BidderName = rd.GetString(3),
                Amount = rd.GetDecimal(4),
                BidTime = rd.GetDateTime(5)
            });
        }

        return list;
    }

    private async Task<bool> ReserveForBidAsync(
        NpgsqlConnection conn, NpgsqlTransaction tx,
        int userId, decimal amount, int bidId, CancellationToken ct)
    {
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
            return false;
        }

        var newBalance = balance - amount;

        const string updUser = @"UPDATE users SET balance = @rb WHERE id = @uid";
        await using var updCmd = new NpgsqlCommand(updUser, conn, tx);
        updCmd.Parameters.AddWithValue("rb", newBalance);
        updCmd.Parameters.AddWithValue("uid", userId);
        await updCmd.ExecuteNonQueryAsync(ct);

        const string insTx = @"
        INSERT INTO balance_transactions
            (user_id, amount, running_balance, type, status, related_bid, created_at)
        VALUES (@uid, @amt, @rb, 'bid_place', 'completed', @bid, now())
    ";
        await using var insCmd = new NpgsqlCommand(insTx, conn, tx);
        insCmd.Parameters.AddWithValue("uid", userId);
        insCmd.Parameters.AddWithValue("amt", -amount);
        insCmd.Parameters.AddWithValue("rb", newBalance);
        insCmd.Parameters.AddWithValue("bid", bidId);
        await insCmd.ExecuteNonQueryAsync(ct);

        return true; // commit left to caller
    }

    private async Task RefundBidAsync(NpgsqlConnection conn, NpgsqlTransaction tx, int userId, decimal amount,
        string? note, int? bidId, CancellationToken ct)
    {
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

        // Update balance
        const string updUser = @"UPDATE users SET balance = @rb WHERE id = @uid";
        await using var updCmd = new NpgsqlCommand(updUser, conn, tx);
        updCmd.Parameters.AddWithValue("rb", newBalance);
        updCmd.Parameters.AddWithValue("uid", userId);
        await updCmd.ExecuteNonQueryAsync(ct);

        // Insert transaction
        const string insTx = @"
            INSERT INTO balance_transactions
                (user_id, amount, running_balance, type, status, related_bid, note, created_at)
            VALUES (@uid, @amt, @rb, 'bid_refund', 'completed', @bid, @note, now())
        ";
        await using var insCmd = new NpgsqlCommand(insTx, conn, tx);
        insCmd.Parameters.AddWithValue("uid", userId);
        insCmd.Parameters.AddWithValue("amt", amount);
        insCmd.Parameters.AddWithValue("rb", newBalance);
        insCmd.Parameters.AddWithValue("bid", bidId != null ? bidId : DBNull.Value);
        insCmd.Parameters.AddWithValue("note", note ?? string.Empty);
        await insCmd.ExecuteNonQueryAsync(ct);
    }
}