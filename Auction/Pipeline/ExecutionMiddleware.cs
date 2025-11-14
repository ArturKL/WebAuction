using Microsoft.Extensions.DependencyInjection;
using Auction.Core;
using Auction.Helpers;

namespace Auction.Pipeline;

public sealed class ExecutionMiddleware(IServiceProvider sp) : BaseMiddleware
{ 
    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        var entry = ctx.Route;
        if (entry is null)
        {
            await next(); // не найден роут — отдаём статику
            return;
        }

        if (!IsAuthorized(entry.Auth, ctx))
        {
            throw new UnauthorizedAccessException();
        }

        var controller = sp.GetService(entry.ControllerType)
                         ?? sp.GetRequiredService(entry.ControllerType);

        if (controller is BaseController bc)
        {
            bc.HttpContext = ctx;
        }
        
        var args = new List<object?>();

        foreach (var p in entry.Action.GetParameters())
        {
            if (entry.ModelParam != null && p == entry.ModelParam)
            {
                args.Add(ctx.BoundModel);
            }
            else if (ctx.RouteValues?.TryGetValue(p.Name!, out var raw) == true)
            {
                args.Add(ConvertSimple(raw, p.ParameterType));
            }
            else
            {
                args.Add(Type.Missing);
            }
        }

        var result = entry.Action.Invoke(controller, args.ToArray());

        if (result is Task<IActionResult> taskActionResult)
        {
            var actionResult = await taskActionResult.ConfigureAwait(false);
            
            await actionResult.ExecuteAsync(ctx, ct);
        }
        else
        {
            ctx.Response.StatusCode = 204;
        }
    }

    private static bool IsAuthorized(AuthorizeAttribute? auth, HttpContextEx ctx)
    {
        if (auth is null || auth.AllowAnonymous || !auth.Required.HasFlag(AuthTokenKind.Jwt))
        {
            return true;
        }

        if (ctx.AuthUser is null)
        {
            return false;
        }

        return auth.Role is null ||
               string.Equals(ctx.AuthUser?.Role, auth.Role, StringComparison.OrdinalIgnoreCase);
    }

    private static object? ConvertSimple(string value, Type type)
    {
        if (type == typeof(string))
        {
            return value;
        }

        if (type == typeof(int) && int.TryParse(value, out var integer))
        {
            return integer;
        }
        
        if (type == typeof(long) && long.TryParse(value, out var l))
        {
            return l;
        }

        if (type == typeof(Guid) && Guid.TryParse(value, out var guid))
        {
            return guid;
        }
        
        if (type == typeof(bool) && bool.TryParse(value, out var b))
        {
            return b;
        }

        return Convert.ChangeType(value, type);
    }
}