namespace Auction.Core;

public interface IActionResult
{
    Task ExecuteAsync(HttpContextEx ctx, CancellationToken ct);
}