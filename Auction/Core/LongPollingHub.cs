using System.Collections.Concurrent;
using Auction.Helpers;

namespace Auction.Core;

public class LongPollingHub : ILongPollingHub
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<object>> _queues = new();
    private readonly ConcurrentDictionary<string, ConcurrentBag<HttpContextEx>> _waiting = new();

    public void Publish(string channel, object message)
    {
        var queue = _queues.GetOrAdd(channel, _ => new ConcurrentQueue<object>());
        queue.Enqueue(message);
        while (queue.Count > 20 && queue.TryDequeue(out _))
        {
        }

        // send immediately to waiting clients
        if (_waiting.TryRemove(channel, out var clients))
        {
            foreach (var c in clients)
            {
                _ = c.Response.WriteJsonAsync(new { updates = new[] { message } });
            }
        }
    }

    public void RegisterWaiter(string channel, HttpContextEx ctx)
    {
        var bag = _waiting.GetOrAdd(channel, _ => new ConcurrentBag<HttpContextEx>());
        bag.Add(ctx);

        // timeout (30s)
        _ = Task.Delay(300000, ctx.RequestAborted).ContinueWith(async _ =>
        {
            if (ctx.Response.OutputStream.CanWrite)
            {
                await ctx.Response.WriteJsonAsync(new { updates = Array.Empty<object>() });
                ctx.Response.OutputStream.Close();
                ctx.Response.Close();
            }
        }, TaskScheduler.Default);
    }
}