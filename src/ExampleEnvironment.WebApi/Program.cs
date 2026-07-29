using MassTransit;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using Serilog;
using StackExchange.Redis;
using ExampleEnvironment.WebApi.Data;
using ExampleEnvironment.WebApi.Endpoints;
using ExampleEnvironment.WebApi.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, loggerConfiguration) =>
{
    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithProperty("Application", "ExampleEnvironment")
        .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
        .WriteTo.Console();

    var seqServerUrl = context.Configuration["Seq:ServerUrl"];
    if (!string.IsNullOrEmpty(seqServerUrl))
    {
        loggerConfiguration.WriteTo.Seq(seqServerUrl);
    }
});

var postgresConnectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings:Postgres is not configured");
var redisConnectionString = builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException("ConnectionStrings:Redis is not configured");
var mongoConnectionString = builder.Configuration.GetConnectionString("MongoDb")
    ?? throw new InvalidOperationException("ConnectionStrings:MongoDb is not configured");
var mongoDatabaseName = builder.Configuration["Mongo:Database"] ?? "app";

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(postgresConnectionString));

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnectionString;
    options.InstanceName = "cache:";
});

var redisOptions = ConfigurationOptions.Parse(redisConnectionString);
redisOptions.AllowAdmin = true; // needed for FLUSHALL on startup reset
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisOptions));

builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConnectionString));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(mongoDatabaseName));

var rabbitHost = builder.Configuration["RabbitMq:Host"]
    ?? throw new InvalidOperationException("RabbitMq:Host is not configured");
var rabbitPort = ushort.Parse(builder.Configuration["RabbitMq:Port"] ?? "5672");
var rabbitUsername = builder.Configuration["RabbitMq:Username"]
    ?? throw new InvalidOperationException("RabbitMq:Username is not configured");
var rabbitPassword = builder.Configuration["RabbitMq:Password"]
    ?? throw new InvalidOperationException("RabbitMq:Password is not configured");

builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();
    x.AddDelayedMessageScheduler();

    x.AddConsumer<DirectMessageConsumer>();
    x.AddConsumer<BroadcastFirstConsumer>();
    x.AddConsumer<BroadcastSecondConsumer>();

    // Test environment: queues live only while the API is running.
    x.AddConfigureEndpointsCallback((_, cfg) =>
    {
        if (cfg is IRabbitMqReceiveEndpointConfigurator rabbit)
        {
            rabbit.Durable = false;
            rabbit.AutoDelete = true;
        }
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitHost, rabbitPort, "/", host =>
        {
            host.Username(rabbitUsername);
            host.Password(rabbitPassword);
        });

        cfg.UseDelayedMessageScheduler();
        cfg.ConfigureEndpoints(context);
    });
});

builder.Services.AddMediator(x => x.AddConsumer<EchoConsumer>());

var app = builder.Build();

app.UseSerilogRequestLogging();

// Test environment: drop and recreate all storages on every startup.
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    logger.LogInformation("Startup reset: dropping and recreating PostgreSQL database");
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.EnsureDeletedAsync();
    await dbContext.Database.EnsureCreatedAsync();
    await dbContext.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS vector;");

    logger.LogInformation("Startup reset: dropping MongoDB database {Database}", mongoDatabaseName);
    var mongoClient = scope.ServiceProvider.GetRequiredService<IMongoClient>();
    await mongoClient.DropDatabaseAsync(mongoDatabaseName);

    logger.LogInformation("Startup reset: flushing all Redis databases");
    var redis = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>();
    foreach (var endpoint in redis.GetEndPoints())
    {
        await redis.GetServer(endpoint).FlushAllDatabasesAsync();
    }

    logger.LogInformation("Startup reset: completed");
}

app.MapGet("/", (ILogger<Program> logger) =>
{
    logger.LogInformation("Hello endpoint called at {CalledAt}", DateTimeOffset.UtcNow);
    return "Hello World!";
});
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.MapRedisEndpoints();
app.MapPostgresEndpoints();
app.MapMongoEndpoints();
app.MapRabbitEndpoints();

app.Run();
