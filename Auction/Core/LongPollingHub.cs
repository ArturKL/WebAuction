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
                _ = c.Response.WriteJsonAsync(new { updates = new[] { message } }).ContinueWith(t =>
                {
                    // Release semaphore when response is sent
                    c.OnLongPollClose?.Invoke();
                }, TaskScheduler.Default);
            }
        }
    }

    public void RegisterWaiter(string channel, HttpContextEx ctx, Action? onClose = null)
    {
        var bag = _waiting.GetOrAdd(channel, _ => new ConcurrentBag<HttpContextEx>());
        bag.Add(ctx);

        // timeout (10s)
        _ = Task.Delay(10000, ctx.RequestAborted).ContinueWith(async t =>
        {
            // Remove from waiting list
            if (_waiting.TryGetValue(channel, out var currentBag))
            {
                var newBag = new ConcurrentBag<HttpContextEx>();
                foreach (var c in currentBag)
                {
                    if (c != ctx)
                    {
                        newBag.Add(c);
                    }
                }
                _waiting.TryUpdate(channel, newBag, currentBag);
            }

            if (ctx.Response.OutputStream.CanWrite && !t.IsCanceled)
            {
                try
                {
                    await ctx.Response.WriteJsonAsync(new { updates = Array.Empty<object>() });
                }
                catch
                {
                    // Connection may have closed
                }
            }

            // Release semaphore when connection closes
            onClose?.Invoke();
        }, TaskScheduler.Default);

        // Also handle when connection is aborted
        ctx.RequestAborted.Register(() =>
        {
            // Remove from waiting list
            if (_waiting.TryGetValue(channel, out var currentBag))
            {
                var newBag = new ConcurrentBag<HttpContextEx>();
                foreach (var c in currentBag)
                {
                    if (c != ctx)
                    {
                        newBag.Add(c);
                    }
                }
                _waiting.TryUpdate(channel, newBag, currentBag);
            }
            onClose?.Invoke();
        });
    }
}