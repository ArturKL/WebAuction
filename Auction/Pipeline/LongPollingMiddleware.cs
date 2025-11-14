using Auction.Core;

namespace Auction.Pipeline;

public class LongPollingMiddleware(ILongPollingHub hub) : BaseMiddleware
{
    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        var path = ctx.Request.Url!.AbsolutePath;

        if (path == "/api/bids/poll")
        {
            var listingId = ctx.Request.QueryString["listingId"];
            if (string.IsNullOrWhiteSpace(listingId))
            {
                ctx.Response.StatusCode = 400;
                ctx.Response.Close();
                return;
            }

            hub.RegisterWaiter($"listing:{listingId}", ctx, ctx.OnLongPollClose);
            ctx.IsLongPollRequest = true;
            return;
        }

        if (path == "/api/notifications/poll")
        {
            var userId = ctx.AuthUser?.Id;
            if (userId is null)
            {
                ctx.Response.StatusCode = 401;
                ctx.Response.Close();
                return;
            }

            hub.RegisterWaiter($"user:{userId}", ctx, ctx.OnLongPollClose);
            ctx.IsLongPollRequest = true;
            return;
        }

        await next();
    }
}