using Npgsql;

namespace Auction.Database;

public class WatchlistRepository : IWatchlistRepository
{
    private readonly NpgsqlDataSource _ds;

    public WatchlistRepository(NpgsqlDataSource ds)
    {
        _ds = ds;
    }

    public async Task<IEnumerable<ListingRow>> GetWatchlistAsync(int userId, CancellationToken ct)
    {
        const string sql = @"
            SELECT l.id, l.seller_id, l.title, l.description, get_current_price(l.id), l.starting_price, l.end_time, l.status
            FROM watchlist w
            INNER JOIN listings l ON w.listing_id = l.id
            WHERE w.user_id = @userId
            ORDER BY w.added_at DESC";

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);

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

    public async Task AddAsync(int userId, int listingId, CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO watchlist (user_id, listing_id)
            VALUES (@userId, @listingId)
            ON CONFLICT (user_id, listing_id) DO NOTHING";

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("listingId", listingId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task RemoveAsync(int userId, int listingId, CancellationToken ct)
    {
        const string sql = @"
            DELETE FROM watchlist
            WHERE user_id = @userId AND listing_id = @listingId";

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("listingId", listingId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IEnumerable<int>> GetWatchlistUserIdsAsync(int listingId, CancellationToken ct)
    {
        const string sql = @"
            SELECT user_id
            FROM watchlist
            WHERE listing_id = @listingId";

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("listingId", listingId);
        
        var userIds = new List<int>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            userIds.Add(rd.GetInt32(0));
        }

        return userIds;
    }
}