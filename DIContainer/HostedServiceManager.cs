using Microsoft.Extensions.DependencyInjection;

namespace DIContainer;

public class HostedServiceManager
{
    private readonly IServiceProvider _sp;
    private readonly List<IHostedService> _services = [];

    public HostedServiceManager(IServiceProvider sp)
    {
        _sp = sp;

        // Collect all registered services that implement IHostedService
        foreach (var desc in ((ServiceProvider)sp).GetDescriptors())
        {
            if (typeof(IHostedService).IsAssignableFrom(desc.ServiceType))
            {
                _services.Add((IHostedService)_sp.GetRequiredService(desc.ServiceType));
            }
        }
    }

    public async Task StartAsync(CancellationToken ct)
    {
        foreach (var svc in _services)
            await svc.StartAsync(ct);
    }

    public async Task StopAsync(CancellationToken ct)
    {
        foreach (var svc in _services)
            await svc.StopAsync(ct);
    }
}
