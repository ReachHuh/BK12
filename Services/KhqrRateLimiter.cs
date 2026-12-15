using Microsoft.Extensions.Caching.Memory;

namespace _bk12.Services
{
    public sealed class KhqrRateLimiter
    {
        private readonly IMemoryCache _cache;
        private readonly object _lock = new();
        private const int MaxGenerations = 3;
        private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

        public KhqrRateLimiter(IMemoryCache cache)
        {
            _cache = cache;
        }

        public bool TryConsume(string key, out TimeSpan retryAfter, out int remaining)
        {
            retryAfter = TimeSpan.Zero;
            remaining = MaxGenerations;

            if (string.IsNullOrWhiteSpace(key))
            {
                key = "anonymous";
            }

            var cacheKey = $"khqr:limit:{key}";
            var now = DateTime.UtcNow;

            lock (_lock)
            {
                var timestamps = _cache.GetOrCreate(cacheKey, entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = Window;
                    return new List<DateTime>();
                })!;

                timestamps.RemoveAll(ts => now - ts >= Window);

                if (timestamps.Count >= MaxGenerations)
                {
                    var oldest = timestamps[0];
                    var wait = Window - (now - oldest);
                    retryAfter = wait > TimeSpan.Zero ? wait : TimeSpan.FromSeconds(1);
                    remaining = 0;
                    _cache.Set(cacheKey, timestamps, Window);
                    return false;
                }

                timestamps.Add(now);
                remaining = MaxGenerations - timestamps.Count;
                _cache.Set(cacheKey, timestamps, Window);
                return true;
            }
        }
    }
}