using System.Net;
using Auction.Entities;

namespace Auction.Core;

public class HttpContextEx
{
    public HttpContextEx(HttpListenerContext raw, CancellationTokenSource token)
    {
        Raw = raw;

        Raw.Response.OutputStream
            .BeginWrite([], 0, 0, _ =>
            {
                if (!Raw.Response.OutputStream.CanWrite)
                {
                    token.Cancel();
                }
            }, null);

        RequestAborted = token.Token;
    }

    public HttpListenerContext Raw { get; }

    public HttpListenerRequest Request => Raw.Request;
    public HttpListenerResponse Response => Raw.Response;

    public User? AuthUser { get; set; }
    public bool IsAuthenticated { get; set; }

    public object? BoundModel { get; set; }
    public Dictionary<string, object> Items { get; } = new();

    public RouteEntry? Route { get; set; }
    public Dictionary<string, string>? RouteValues { get; set; }

    public CancellationToken RequestAborted { get; }
    
    public bool IsLongPollRequest { get; set; }
    
    public Action? OnLongPollClose { get; set; }
}