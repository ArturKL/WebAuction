namespace Auction.Core;

public interface ILongPollingHub
{
    void Publish(string channel, object message);
    void RegisterWaiter(string channel, HttpContextEx ctx, Action? onClose = null);
}
