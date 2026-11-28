using System.Collections.Concurrent;

namespace ObiKargo.Api.Features.Support;

/// <summary>
/// Sliding-window limiter for the public chat endpoint, keyed by session id and client IP. In-memory: the demo runs a
/// single API instance.
/// </summary>
public sealed class SupportChatRateLimiter
{
    private const int Limit = 10;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, ConcurrentQueue<DateTimeOffset>> _requests = new();

    public bool TryAcquire(string key)
    {
        var now = DateTimeOffset.UtcNow;
        var queue = _requests.GetOrAdd(key, _ => new ConcurrentQueue<DateTimeOffset>());
        lock (queue)
        {
            while (queue.TryPeek(out var timestamp) && now - timestamp > Window)
            {
                queue.TryDequeue(out _);
            }

            if (queue.Count >= Limit)
            {
                return false;
            }

            queue.Enqueue(now);
            return true;
        }
    }
}
