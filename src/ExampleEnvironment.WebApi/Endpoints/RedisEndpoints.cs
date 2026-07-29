using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;

namespace ExampleEnvironment.WebApi.Endpoints;

public record RedisCacheWriteRequest(string Value, int? TtlSeconds);

public record RedisDbWriteRequest(string Value);

public static class RedisEndpoints
{
    private sealed class Log;

    public static IEndpointRouteBuilder MapRedisEndpoints(this IEndpointRouteBuilder routes)
    {
        var cache = routes.MapGroup("/redis/cache");

        cache.MapPost("/{key}", async (string key, RedisCacheWriteRequest request,
            IDistributedCache distributedCache, ILogger<Log> logger) =>
        {
            var options = new DistributedCacheEntryOptions();
            if (request.TtlSeconds is { } ttl)
            {
                options.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(ttl);
            }

            await distributedCache.SetStringAsync(key, request.Value, options);
            logger.LogInformation("Redis cache SET {Key} (ttl: {TtlSeconds}s)", key, request.TtlSeconds);
            return Results.Ok(new { key, written = true });
        });

        cache.MapGet("/{key}", async (string key, IDistributedCache distributedCache, ILogger<Log> logger) =>
        {
            var value = await distributedCache.GetStringAsync(key);
            logger.LogInformation("Redis cache GET {Key} (found: {Found})", key, value is not null);
            return value is null ? Results.NotFound() : Results.Ok(new { key, value });
        });

        var db = routes.MapGroup("/redis/db");

        db.MapPost("/{dbIndex:int}/{key}", async (int dbIndex, string key, RedisDbWriteRequest request,
            IConnectionMultiplexer redis, ILogger<Log> logger) =>
        {
            if (dbIndex is < 0 or > 15)
            {
                return Results.BadRequest(new { error = "dbIndex must be between 0 and 15" });
            }

            await redis.GetDatabase(dbIndex).StringSetAsync(key, request.Value);
            logger.LogInformation("Redis db {DbIndex} SET {Key}", dbIndex, key);
            return Results.Ok(new { dbIndex, key, written = true });
        });

        db.MapGet("/{dbIndex:int}/{key}", async (int dbIndex, string key,
            IConnectionMultiplexer redis, ILogger<Log> logger) =>
        {
            if (dbIndex is < 0 or > 15)
            {
                return Results.BadRequest(new { error = "dbIndex must be between 0 and 15" });
            }

            var value = await redis.GetDatabase(dbIndex).StringGetAsync(key);
            logger.LogInformation("Redis db {DbIndex} GET {Key} (found: {Found})", dbIndex, key, value.HasValue);
            return value.HasValue
                ? Results.Ok(new { dbIndex, key, value = value.ToString() })
                : Results.NotFound();
        });

        return routes;
    }
}
