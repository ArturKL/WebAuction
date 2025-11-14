using System.Reflection;
using Npgsql;
using Auction.Core;
using Auction.Database;
using Auction.Helpers;
using Auction.Pipeline;
using ServiceCollection = DIContainer.ServiceCollection;

var services = new ServiceCollection();

services.AddScoped<IUserRepository, UserRepository>();
services.AddScoped<IListingRepository, ListingRepository>();
services.AddScoped<IBidRepository, BidRepository>();
services.AddScoped<INotificationRepository, NotificationRepository>();
services.AddScoped<IWatchlistRepository, WatchlistRepository>();
services.AddScoped<IWalletRepository, WalletRepository>();

services.AddSingleton<AuthMiddleware>();
services.AddSingleton<RouteTable>();
services.AddSingleton<ExceptionHandlingMiddleware>();
services.AddSingleton<ValidationMiddleware>();
services.AddSingleton<RoutingMiddleware>();
services.AddSingleton(new StaticMiddleware(Path.Combine(AppContext.BaseDirectory, "public")));
services.AddSingleton<ExecutionMiddleware>();
services.AddSingleton<ILongPollingHub, LongPollingHub>();
services.AddSingleton<LongPollingMiddleware>();

services.RegisterValidators(Assembly.GetExecutingAssembly());
services.AddControllers();

var maxConcurrentRequests = 50 * Environment.ProcessorCount;

services.AddSingleton(_ =>
{
    var dataSourceBuilder =
        new NpgsqlDataSourceBuilder("Host=localhost;Username=postgres;Password=postgres;Database=auction");
    return dataSourceBuilder.Build();
});


var sp = services.BuildServiceProvider();
sp.UseControllers();

var pipeline = new MiddlewarePipeline()
    .Use<ExceptionHandlingMiddleware>()
    .Use<AuthMiddleware>()
    .Use<LongPollingMiddleware>()
    .Use<RoutingMiddleware>()
    .Use<ValidationMiddleware>()
    .Use<ExecutionMiddleware>()
    .Use<StaticMiddleware>();

var server = new HttpServer("http://localhost:5000/", pipeline, sp, maxConcurrentRequests);

var cts = new CancellationTokenSource();

await server.StartAsync(cts);