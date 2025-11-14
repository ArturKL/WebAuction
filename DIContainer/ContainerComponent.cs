namespace DIContainer;

public class ContainerComponent
{
    public Type ServiceType { get; init; } = default!;
    public Type? ImplementationType { get; init; }
    public ServiceLifetime Lifetime { get; init; }
    public object? ImplementationInstance { get; set; }

    public Func<IServiceProvider, object>? Factory { get; init; }
}