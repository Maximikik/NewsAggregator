using Microsoft.Extensions.Caching.Memory;
using NewsAggregator.Application.Common.Caching;
using System.Collections.Concurrent;

namespace NewsAggregator.Infrastructure.Caching;

public class MemoryCacheService(
    IMemoryCache _cache)
    : ICacheService
{
    private readonly ConcurrentDictionary<string, byte> _keys = new();

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_cache.Get<T>(key));
    }

    public Task SetAsync<T>(
        string key,
        T value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        var options = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(expiration)
            .RegisterPostEvictionCallback((evictedKey, _, reason, _) =>
            {
                if (reason == EvictionReason.Expired)
                {
                    _keys.TryRemove((string)evictedKey, out _);
                }
            });

        _keys[key] = 0;

        _cache.Set(key, value, options);

        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _keys.TryRemove(key, out _);

        _cache.Remove(key);

        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var keys = _keys.Keys
            .Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        foreach (var key in keys)
        {
            _keys.TryRemove(key, out _);

            _cache.Remove(key);
        }

        return Task.CompletedTask;
    }
}