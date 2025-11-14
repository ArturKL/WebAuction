using Auction.Core;
using Auction.Helpers;

namespace Auction.Pipeline;

public class AuthMiddleware : BaseMiddleware
{
    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        var user = ctx.Request.GetUser();
        ctx.AuthUser = user;
        ctx.IsAuthenticated = user != null;

        await next();
    }
}