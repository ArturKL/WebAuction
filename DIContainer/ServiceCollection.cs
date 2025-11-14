using Microsoft.Extensions.DependencyInjection;

namespace DIContainer;

public class ServiceCollection
{
    private readonly List<ContainerComponent> _descriptors = [];

    public ServiceCollection AddHostedService<THosted>()
        where THosted : class, IHostedService
    {
        AddSingleton<IHostedService, THosted>();
        return this;
    }
    
    public ServiceCollection AddSingleton<TService, TImpl>()
        where TImpl : class, TService
    {
        _descriptors.Add(new ContainerComponent()
        {
            Lifetime = ServiceLifetime.Singleton,
            ServiceType = typeof(TService),
            ImplementationType = typeof(TImpl)
        });
        return this;
    }

    public ServiceCollection AddSingleton<TService>(TService instance)
        where TService : class
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Singleton,
            ServiceType = typeof(TService),
            ImplementationInstance = instance
        });
        return this;
    }

    public ServiceCollection AddSingleton<TService>(Func<IServiceProvider, TService> factory)
        where TService : class
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Singleton,
            ServiceType = typeof(TService),
            Factory = sp => factory(sp)
        });
        return this;
    }

    public ServiceCollection AddSingleton<TService>()
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Singleton,
            ServiceType = typeof(TService),
            ImplementationType = typeof(TService)
        });
        return this;
    }

    public ServiceCollection AddTransient<TService, TImpl>()
        where TImpl : class, TService
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Transient,
            ServiceType = typeof(TService),
            ImplementationType = typeof(TImpl)
        });
        return this;
    }

    public ServiceCollection AddTransient(Type service, Type impl)
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Transient,
            ServiceType = service,
            ImplementationType = impl
        });
        return this;
    }

    public ServiceCollection AddTransient<TService>(TService instance)
        where TService : class
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Transient,
            ServiceType = typeof(TService),
            ImplementationInstance = instance
        });
        return this;
    }

    public ServiceCollection AddTransient<TService>(Func<IServiceProvider, TService> factory)
        where TService : class
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Transient,
            ServiceType = typeof(TService),
            Factory = factory
        });
        return this;
    }

    public ServiceCollection AddTransient<TService>()
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Transient,
            ServiceType = typeof(TService),
            ImplementationType = typeof(TService)
        });
        return this;
    }

    public ServiceCollection AddScoped<TService, TImpl>()
        where TImpl : class, TService
    {
        _descriptors.Add(new()
        {
            ServiceType = typeof(TService),
            ImplementationType = typeof(TImpl),
            Lifetime = ServiceLifetime.Scoped
        });
        return this;
    }

    public ServiceCollection AddScoped<TService>(Func<IServiceProvider, TService> factory)
        where TService : class
    {
        _descriptors.Add(new()
        {
            ServiceType = typeof(TService),
            Factory = factory,
            Lifetime = ServiceLifetime.Scoped
        });
        return this;
    }

    public ServiceCollection AddScoped<TService>()
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Scoped,
            ServiceType = typeof(TService),
            ImplementationType = typeof(TService)
        });
        return this;
    }

    public ServiceCollection AddScoped(Type service)
    {
        _descriptors.Add(new()
        {
            Lifetime = ServiceLifetime.Scoped,
            ServiceType = service,
            ImplementationType = service
        });
        return this;
    }

    private void ValidateDependencies()
    {
        foreach (var descriptor in _descriptors)
        {
            if (descriptor.ImplementationType is null)
                continue;

            ValidateDescriptor(descriptor, new Stack<Type>(), descriptor.Lifetime);
        }
    }

    private void ValidateDescriptor(ContainerComponent descriptor, Stack<Type> stack, ServiceLifetime rootLifetime)
    {
        if (descriptor.ImplementationType is null)
            return;

        if (stack.Contains(descriptor.ImplementationType))
        {
            return;
        }

        stack.Push(descriptor.ImplementationType);

        var ctor = descriptor.ImplementationType
            .GetConstructors()
            .OrderByDescending(c => c.GetParameters().Length)
            .FirstOrDefault();

        if (ctor == null)
        {
            stack.Pop();
            return;
        }

        foreach (var param in ctor.GetParameters())
        {
            if (IsBuiltInService(param.ParameterType))
            {
                continue;
            }
            
            var dependency = _descriptors
                .LastOrDefault(d => d.ServiceType == param.ParameterType);

            if (dependency == null)
            {
                throw new InvalidOperationException(
                    $"Cannot resolve dependency {param.ParameterType} for {descriptor.ImplementationType?.Name}");
            }

            if (!CorrectLifetimeChain(rootLifetime, dependency.Lifetime))
            {
                throw new InvalidOperationException(
                    $"Invalid lifetime chain: root {rootLifetime.ToString()} ({descriptor.ImplementationType?.Name}) " +
                    $"depends (directly or indirectly) on {dependency.Lifetime.ToString()} " +
                    $"({dependency.ImplementationType?.Name ?? dependency.ServiceType.Name}).");
            }

            // рекурсивная проверка зависимостей потомка
            ValidateDescriptor(dependency, stack, rootLifetime);
        }

        stack.Pop();
    }

    private bool CorrectLifetimeChain(ServiceLifetime root, ServiceLifetime dep)
    {
        if (root == ServiceLifetime.Singleton)
        {
            return dep == ServiceLifetime.Singleton;
        }

        if (root == ServiceLifetime.Scoped)
        {
            return dep != ServiceLifetime.Transient;
        }

        return true;
    }

    public ServiceProvider BuildServiceProvider(bool validateScopes = true)
    {
        // if (validateScopes)
        //     ValidateDependencies();

        return new ServiceProvider(_descriptors);
    }

    private static bool IsBuiltInService(Type serviceType)
    {
        return serviceType == typeof(IServiceProvider) || serviceType == typeof(IServiceScopeFactory);
    }
}