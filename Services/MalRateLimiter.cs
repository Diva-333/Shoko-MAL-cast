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

    public async Task WaitAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var intervalMs = Math.Clamp(configurationProvider.Load().MinRequestIntervalMs, 100, 10000);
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
