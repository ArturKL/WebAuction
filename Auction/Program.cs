using System.Reflection;
using Npgsql;
using Auction.Core;
using Auction.Database;
using Auction.Helpers;
using Auction.Pipeline;
using DIContainer;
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

services.AddHostedService<AuctionClosingService>();

services.RegisterValidators(Assembly.GetExecutingAssembly());
services.AddControllers();

var maxConcurrentRequests = 50 * Environment.ProcessorCount;
var connectionString = "Host=localhost;Username=postgres;Password=postgres;Database=auction";

services.AddSingleton(_ =>
{
    var dataSourceBuilder =
        new NpgsqlDataSourceBuilder(connectionString);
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

var hostedManager = new HostedServiceManager(sp);

var cts = new CancellationTokenSource();

// Start background services
await hostedManager.StartAsync(cts.Token);

var server = new HttpServer("http://localhost:5000/", pipeline, sp, maxConcurrentRequests);
await server.StartAsync(cts);

// Stop background services on exit
await hostedManager.StopAsync(new CancellationToken());