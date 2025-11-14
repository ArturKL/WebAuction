using Auction.Entities;
using Auction.Database;

namespace Auction.Database;

public interface IUserRepository : IRepository<User>
{
    public Task<UserRow?> GetByEmailAsync(string email, CancellationToken ct);
    
    public Task<RefreshToken> SaveRefreshTokenAsync(RefreshToken rt, RefreshToken? previous, CancellationToken ct);

    public Task<RefreshToken?> FindRefreshTokenAsync(string hash, CancellationToken ct);
    
    public Task RevokeTokenChainAsync(RefreshToken token, CancellationToken ct);
}

public class UserRow
{
    public int Id { get; init; }
    public string Email { get; init; } = "";
    public string Hash { get; init; } = "";
    public string Salt { get; init; } = "";
    public string Role { get; init; } = "user";
}
