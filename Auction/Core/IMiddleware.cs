namespace Auction.Core;

public interface IMiddleware
{
    Task InvokeAsync(HttpContextEx ctx, Func<Task> next);
}