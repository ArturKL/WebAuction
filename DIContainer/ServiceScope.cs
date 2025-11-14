using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace DIContainer;

public class ServiceScope : IServiceScope, IServiceProvider
{
    private readonly Dictionary<Type, object> _scopedInstances = new();
    private readonly Dictionary<Type, bool> _creationStack = new();
    private readonly List<ContainerComponent> _descriptors;
    private readonly Dictionary<Type, object> _rootSingletons;
    private bool _disposed;

    public IServiceProvider ServiceProvider => this;

    public ServiceScope(List<ContainerComponent> descriptors, Dictionary<Type, object> singletons)
    {
        _descriptors = descriptors;
        _descriptors.Add(new ContainerComponent
        {
            ServiceType = typeof(IServiceScopeFactory),
            Lifetime = ServiceLifetime.Singleton,
            ImplementationInstance = this
        });
        _rootSingletons = singletons;
    }

    public object? GetService(Type serviceType)
    {
        if (serviceType == typeof(IServiceProvider))
        {
            return this;
        }

        var descriptor = _descriptors.LastOrDefault(x => x.ServiceType == serviceType)
                         ?? _descriptors.LastOrDefault(x => x.ImplementationType == serviceType);

        if (descriptor is null)
        {
            return null;
        }

        // --- singleton ---
        if (descriptor.Lifetime == ServiceLifetime.Singleton &&
            _rootSingletons.TryGetValue(serviceType, out var singleton))
        {
            return singleton;
        }

        // --- scoped cache ---
        if (descriptor.Lifetime == ServiceLifetime.Scoped &&
            _scopedInstances.TryGetValue(serviceType, out var scoped))
        {
            return scoped;
        }

        // --- создаем ---
        var instance = CreateInstance(descriptor);

        switch (descriptor.Lifetime)
        {
            case ServiceLifetime.Singleton:
                _rootSingletons[serviceType] = instance!;
                break;
            case ServiceLifetime.Scoped:
                _scopedInstances[serviceType] = instance!;
                break;
        }

        return instance;
    }

    public T GetRequiredService<T>()
    {
        return (T)(GetService(typeof(T))
                   ?? throw new InvalidOperationException($"Service {typeof(T)} not registered."));
    }

    private object CreateInstance(ContainerComponent descriptor)
    {
        if (descriptor.Factory != null)
        {
            return descriptor.Factory(this);
        }

        var implementationType = descriptor.ImplementationType ?? descriptor.ServiceType;

        if (!_creationStack.TryAdd(implementationType, true))
        {
            throw new InvalidOperationException($"Circular dependency detected: {implementationType}");
        }

        try
        {
            var constructor = GetConstructor(implementationType);

            var parameters = constructor
                .GetParameters()
                .Select(pInfo => GetService(pInfo.ParameterType)
                                 ?? throw new ArgumentException($"Cannot resolve dependency {pInfo.ParameterType} for {implementationType}"))
                .ToArray();

            return constructor.Invoke(parameters);
        }
        finally
        {
            _creationStack.Remove(implementationType);
        }
    }

    private ConstructorInfo GetConstructor(Type implementationType)
    {
        return implementationType
                   .GetConstructors()
                   .OrderByDescending(c => c.GetParameters().Length)
                   .FirstOrDefault()
               ?? throw new InvalidOperationException($"No public constructors found for {implementationType}");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        
        foreach (var scoped in _scopedInstances.Values)
        {
            if (scoped is IDisposable disp)
            {
                disp.Dispose();
            }
        }

        _scopedInstances.Clear();
    }
}