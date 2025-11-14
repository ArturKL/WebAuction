using Auction.Entities;
using Auction.Helpers;
using Npgsql;

namespace Auction.Database;

public sealed class UserRepository : IUserRepository
{
    private readonly NpgsqlDataSource _dataSource;
    public UserRepository(NpgsqlDataSource dataSource) => _dataSource = dataSource;

    public async Task<UserRow?> GetByEmailAsync(string email, CancellationToken ct)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);

        var sql = @"select id, email, password_hash, salt, role from users where email=@email";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("email", email);

        await using var rd = await cmd.ExecuteReaderAsync(ct);
        if (await rd.ReadAsync(ct))
        {
            return new UserRow()
            {
                Id = rd.GetInt32(0),
                Email = rd.GetString(1),
                Hash = rd.GetString(2),
                Salt = rd.GetString(3),
                Role = rd.GetString(4)
            };
        }

        return null;
    }

    public async Task<User?> GetByIdAsync(int id, CancellationToken ct)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);

        var sql = @"select id, name, email, balance, role from users where id=@id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var rd = await cmd.ExecuteReaderAsync(ct);
        if (await rd.ReadAsync(ct))
        {
            return new User()
            {
                Id = rd.GetInt32(0),
                Name = rd.GetString(1),
                Email = rd.GetString(2),
                Balance = rd.GetDecimal(3),
                Role = rd.GetString(4)
            };
        }

        return null;
    }

    public async Task<User> CreateAsync(User employee, CancellationToken ct)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);

        var hash = MyPasswordHasher.Hash(employee.Password).Split(";");

        var sql = @"insert into users (name, email, password_hash, salt, role)
                    values (@name, @email, @pass, @salt, @role) returning id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", employee.Name);
        cmd.Parameters.AddWithValue("email", employee.Email);
        cmd.Parameters.AddWithValue("pass", hash[0]);
        cmd.Parameters.AddWithValue("salt", hash[1]);
        cmd.Parameters.AddWithValue("role", employee.Role);

        var id = (int)(await cmd.ExecuteScalarAsync(ct) ??
                       throw new InvalidOperationException("Failed to create to employee"));
        return employee with { Id = id };
    }

    public async Task<RefreshToken> SaveRefreshTokenAsync(RefreshToken rt, RefreshToken? previous, CancellationToken ct)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            const string insertSql = @"
            insert into refresh_tokens (user_id, hash, created_at, expires_at)
            values (@employee, @hash, @created, @expires)
            returning id;
        ";

            await using var insertCmd = new NpgsqlCommand(insertSql, conn, tx);
            insertCmd.Parameters.AddWithValue("employee", rt.UserId);
            insertCmd.Parameters.AddWithValue("hash", rt.Hash);
            insertCmd.Parameters.AddWithValue("created", rt.CreatedAt);
            insertCmd.Parameters.AddWithValue("expires", rt.ExpiresAt);

            var newId = (int)(await insertCmd.ExecuteScalarAsync(ct)
                              ?? throw new InvalidOperationException("Failed to insert refresh token."));

            if (previous != null)
            {
                const string updateSql = @"
                update refresh_tokens
                set revoked_at = NOW(),
                    replaced_by_token_id = @newId
                where id = @prevId;
            ";

                await using var updateCmd = new NpgsqlCommand(updateSql, conn, tx);
                updateCmd.Parameters.AddWithValue("newId", newId);
                updateCmd.Parameters.AddWithValue("prevId", previous.Id);
                await updateCmd.ExecuteNonQueryAsync(ct);
            }

            await tx.CommitAsync(ct);

            return rt with { Id = newId };
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<RefreshToken?> FindRefreshTokenAsync(string hash, CancellationToken ct)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        const string sql = @"
        select id, hash, user_id, created_at, expires_at, revoked_at, replaced_by_token_id
        from refresh_tokens
        where hash = @hash
        limit 1";

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("hash", hash);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        if (await rd.ReadAsync(ct))
        {
            return new RefreshToken()
            {
                Id = rd.GetInt32(0),
                Hash = rd.GetString(1),
                UserId = rd.GetInt32(2),
                CreatedAt = rd.GetDateTime(3),
                ExpiresAt = rd.GetDateTime(4),
                RevokedAt = rd.IsDBNull(5) ? null : rd.GetDateTime(5),
                ReplacedByTokenId = rd.IsDBNull(6) ? null : rd.GetInt32(6)
            };
        }

        return null;
    }

    public async Task RevokeTokenChainAsync(RefreshToken token, CancellationToken ct)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        const string sql = "CALL revoke_token_chain(@id)";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", token.Id);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}