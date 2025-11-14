using Microsoft.Extensions.DependencyInjection;

namespace Auction.Core;

public class MiddlewarePipeline
{
    private readonly List<Type> _middlewares = new();
    
    public MiddlewarePipeline Use<TMiddleware>() where TMiddleware : IMiddleware
    {
        _middlewares.Add(typeof(TMiddleware));
        return this;
    }

    public async Task ExecuteAsync(HttpContextEx ctx, IServiceProvider sp)
    {
        var middlewares = _middlewares
            .Select(m => (IMiddleware)sp.GetRequiredService(m))
            .ToArray();

        var next = () => Task.CompletedTask;

        for (var i = middlewares.Length - 1; i >= 0; i--)
        {
            var current = middlewares[i];
            var nextCopy = next;
            next = () => current.InvokeAsync(ctx, nextCopy);
        }

        await next();
    }
}