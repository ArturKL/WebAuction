using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace DIContainer;

public class ServiceProvider : IServiceProvider, IServiceScopeFactory, IDisposable
{
    private readonly Dictionary<Type, object> _singletons = new();
    private readonly Dictionary<Type, bool> _creationStack = new();
    private readonly List<ContainerComponent> _descriptors;
    private bool _disposed;

    public ServiceProvider(List<ContainerComponent> descriptors)
    {
        _descriptors = descriptors;
        _singletons[typeof(IServiceProvider)] = this;
        _singletons[typeof(IServiceScopeFactory)] = this;
        foreach (var desc in _descriptors)
        {
            if (desc.Lifetime == ServiceLifetime.Singleton && desc.ImplementationInstance != null)
            {
                _singletons[desc.ServiceType] = desc.ImplementationInstance;
            }
        }
    }
    
    public List<ContainerComponent> GetDescriptors() => _descriptors;

    public object? GetService(Type serviceType)
    {
        if (serviceType == typeof(IServiceProvider) || serviceType == typeof(IServiceScopeFactory))
        {
            return this;
        }

        var descriptor = _descriptors.LastOrDefault(x => x.ServiceType == serviceType)
                         ?? _descriptors.LastOrDefault(x => x.ImplementationType == serviceType);

        if (descriptor == null)
        {
            return null;
        }

        if (descriptor.ImplementationInstance != null)
        {
            return descriptor.ImplementationInstance;
        }

        if (descriptor.Lifetime == ServiceLifetime.Singleton &&
            _singletons.TryGetValue(serviceType, out var existing))
        {
            return existing;
        }
        
        if (descriptor.Lifetime == ServiceLifetime.Scoped)
        {
            throw new InvalidOperationException(
                $"Cannot resolve scoped service {serviceType} from root provider. Use CreateScope().");
        }
        
        var instance = CreateInstance(descriptor);

        if (descriptor.Lifetime == ServiceLifetime.Singleton)
        {
            _singletons[serviceType] = instance!;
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

    public IServiceScope CreateScope()
    {
        return new ServiceScope(_descriptors, _singletons);
    }
    
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        foreach (var inst in _singletons.Values)
        {
            if (inst is IDisposable disp)
            {
                disp.Dispose();
            }
        }

        _singletons.Clear();
    }
}