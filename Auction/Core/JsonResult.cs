using Auction.Helpers;

namespace Auction.Core;

public sealed class JsonResult(object? value, int statusCode = 200) : IActionResult
{
    public object? Value { get; } = value;
    public int StatusCode { get; } = statusCode;

    public async Task ExecuteAsync(HttpContextEx ctx, CancellationToken ct)
    {
        await ctx.Response.WriteJsonAsync(value, statusCode, ct);
    }
}