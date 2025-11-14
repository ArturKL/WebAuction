namespace DIContainer;

class Program
{
    interface IService
    {
        public void DoWork();
    }

    class ServiceImplementationOne : IService
    {
        public void DoWork()
        {
            Console.WriteLine("Working...");
        }
    }

    interface IDependency
    {
    }

    class Dependency : IDependency
    {
    }

    class ServiceImplementationTwo(IDependency dependency) : IService
    {
        private IDependency _dependency = dependency;

        public void DoWork()
        {
            Console.WriteLine("Sleeping...");
        }
    }

    class Singleton
    {
        public Guid Guid { get; } = Guid.NewGuid();
    }

    public static void Main()
    {
        var services = new ServiceCollection();

        services.AddTransient<IService, ServiceImplementationOne>();
        services.AddTransient<IService, ServiceImplementationTwo>();
        services.AddTransient<IDependency, Dependency>();
        var sp = services.BuildServiceProvider();
        var service = sp.GetRequiredService<IService>();
        service.DoWork();

        services.AddSingleton<Singleton>();
        sp = services.BuildServiceProvider();
        var singleton = sp.GetRequiredService<Singleton>();
        Console.WriteLine(singleton.Guid);
        var newInstance = sp.GetRequiredService<Singleton>();
        Console.WriteLine(newInstance.Guid);
    }
}