using System.Diagnostics;
using Shoko.Abstractions.Config;

namespace Shoko.Plugin.Mal.Services;

/// <summary>
/// Thread-safe rate limiter enforcing the configured minimum interval between Jikan requests.
/// </summary>
public sealed class MalRateLimiter(ConfigurationProvider<MalConfiguration> configurationProvider) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _lastRequestTimestamp;
    private long _suspendedUntilTicks;

    public void NotifySuspended(DateTime untilUtc)
    {
        var newTicks = untilUtc.ToUniversalTime().Ticks;
        while (true)
        {
            var current = Interlocked.Read(ref _suspendedUntilTicks);
            if (newTicks <= current)
                return;
            if (Interlocked.CompareExchange(ref _suspendedUntilTicks, newTicks, current) == current)
                return;
        }
    }

    public TimeSpan? GetRemainingSuspension()
    {
        var untilTicks = Interlocked.Read(ref _suspendedUntilTicks);
        var remainingTicks = untilTicks - DateTime.UtcNow.Ticks;
        return remainingTicks > 0 ? TimeSpan.FromTicks(remainingTicks) : null;
    }

    public async Task WaitAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var config = configurationProvider.Load();
            var minFloor = string.IsNullOrWhiteSpace(config.JikanApiBaseUrl) ? 1000 : 100;
            var intervalMs = Math.Clamp(config.MinRequestIntervalMs, minFloor, 10000);
            var minInterval = TimeSpan.FromMilliseconds(intervalMs);
            var last = _lastRequestTimestamp;
            if (last != 0)
            {
                var elapsed = Stopwatch.GetElapsedTime(last);
                if (elapsed < minInterval)
                {
                    var remaining = minInterval - elapsed;
                    await Task.Delay(remaining, cancellationToken).ConfigureAwait(false);
                }
            }

            _lastRequestTimestamp = Stopwatch.GetTimestamp();
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();
}
