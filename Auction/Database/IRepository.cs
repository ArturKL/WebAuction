namespace Auction.Database;

public interface IRepository<T>
{
    Task<T?> GetByIdAsync(int id, CancellationToken ct);
    Task<T> CreateAsync(T obj, CancellationToken ct);
}