namespace DIContainer;

public abstract class BackgroundService : IHostedService
{
    private Task? _executingTask;
    private CancellationTokenSource? _cts;

    protected abstract Task ExecuteAsync(CancellationToken ct);

    public Task StartAsync(CancellationToken ct)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        _executingTask = Task.Run(() => ExecuteAsync(_cts.Token), _cts.Token);

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken ct)
    {
        if (_cts == null)
        {
            return;
        }

        _cts.Cancel();

        if (_executingTask != null)
        {
            await Task.WhenAny(_executingTask, Task.Delay(5000, ct));
        }
    }
}