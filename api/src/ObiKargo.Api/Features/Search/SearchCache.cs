using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace ObiKargo.Api.Features.Search;

public sealed class SearchOptions
{
    public const string SectionName = "Search";

    /// <summary>How long the trips found for a (from, to, day) search are reused. 0 turns the cache off.</summary>
    public int CacheSeconds { get; set; } = 30;
}

/// <summary>
/// Short-lived cache of search candidates (A7). An entry depends on every trip it contains, so a booking or a
/// measurement on one trip drops exactly the entries that list it, whatever cities they were searched for.
/// </summary>
public interface ISearchCache
{
    Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, Func<T, IEnumerable<int>> tripIds);

    /// <summary>Drops every cached search that contains the trip. Call after the trip's cargo load changes.</summary>
    void InvalidateTrip(int tripId);
}

public sealed class SearchCache(IMemoryCache cache, Microsoft.Extensions.Options.IOptions<SearchOptions> options) : ISearchCache
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _tripTokens = new();

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, Func<T, IEnumerable<int>> tripIds)
    {
        var seconds = options.Value.CacheSeconds;
        if (seconds <= 0)
        {
            return await factory();
        }

        var cacheKey = "search:" + key;
        if (cache.TryGetValue(cacheKey, out T? cached) && cached is not null)
        {
            return cached;
        }

        var value = await factory();
        var entryOptions = new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds) };
        foreach (var tripId in tripIds(value).Distinct())
        {
            var source = _tripTokens.GetOrAdd(tripId, _ => new CancellationTokenSource());
            entryOptions.AddExpirationToken(new CancellationChangeToken(source.Token));
        }

        cache.Set(cacheKey, value, entryOptions);
        return value;
    }

    public void InvalidateTrip(int tripId)
    {
        if (_tripTokens.TryRemove(tripId, out var source))
        {
            source.Cancel();
            source.Dispose();
        }
    }
}
