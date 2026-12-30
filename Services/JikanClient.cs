using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Shoko.Abstractions.Config;
using Shoko.Abstractions.Connectivity.Suspensions;
using Shoko.Abstractions.Metadata.Providers;

namespace Shoko.Plugin.Mal.Services;

/// <summary>
/// Typed HTTP client for Jikan v4 (MyAnimeList unofficial REST API).
/// </summary>
public sealed class JikanClient(
    HttpClient httpClient,
    MalRateLimiter rateLimiter,
    ConfigurationProvider<MalConfiguration> configurationProvider,
    ISuspensionReporter<MalSuspensionProvider> suspensionReporter,
    ILogger<JikanClient> logger
)
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public async Task<JikanAnimeFull?> GetAnimeFullAsync(int malId, CancellationToken cancellationToken = default)
    {
        var response = await GetJsonAsync<JikanResponse<JikanAnimeFull>>($"anime/{malId}/full", cancellationToken).ConfigureAwait(false);
        return response?.Data;
    }

    public async Task<IReadOnlyList<JikanAnimeCharacterEntry>> GetAnimeCharactersAsync(int malId, CancellationToken cancellationToken = default)
    {
        var response = await GetJsonAsync<JikanListResponse<JikanAnimeCharacterEntry>>($"anime/{malId}/characters", cancellationToken).ConfigureAwait(false);
        return response?.Data ?? [];
    }

    public async Task<IReadOnlyList<JikanAnimeStaffEntry>> GetAnimeStaffAsync(int malId, CancellationToken cancellationToken = default)
    {
        var response = await GetJsonAsync<JikanListResponse<JikanAnimeStaffEntry>>($"anime/{malId}/staff", cancellationToken).ConfigureAwait(false);
        return response?.Data ?? [];
    }

    public async Task<JikanCharacterFull?> GetCharacterAsync(int characterId, CancellationToken cancellationToken = default)
    {
        var response = await GetJsonAsync<JikanResponse<JikanCharacterFull>>($"characters/{characterId}", cancellationToken).ConfigureAwait(false);
        return response?.Data;
    }

    public async Task<JikanPersonFull?> GetPersonAsync(int personId, CancellationToken cancellationToken = default)
    {
        var response = await GetJsonAsync<JikanResponse<JikanPersonFull>>($"people/{personId}", cancellationToken).ConfigureAwait(false);
        return response?.Data;
    }

    public async Task<(IReadOnlyList<JikanAnimeFull> Items, int TotalCount)> SearchAnimeAsync(
        string query,
        int page = 1,
        int limit = 10,
        bool sfw = true,
        CancellationToken cancellationToken = default
    )
    {
        var clampedPage = Math.Max(1, page);
        var clampedLimit = Math.Clamp(limit, 1, 25);
        var encodedQuery = Uri.EscapeDataString(query);
        var relative = $"anime?q={encodedQuery}&page={clampedPage}&limit={clampedLimit}";
        if (sfw)
            relative += "&sfw=true";

        var response = await GetJsonAsync<JikanListResponse<JikanAnimeFull>>(relative, cancellationToken).ConfigureAwait(false);
        if (response is null)
            return ([], 0);

        var total = response.Pagination?.Items?.Total ?? response.Data.Count;
        return (response.Data, total);
    }

    private async Task<T?> GetJsonAsync<T>(string relativePath, CancellationToken cancellationToken) where T : class
    {
        await rateLimiter.WaitAsync(cancellationToken).ConfigureAwait(false);

        var uri = BuildRequestUri(relativePath);
        using var response = await httpClient.GetAsync(uri, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogDebug("Jikan returned 404 for {Uri}.", uri);
            return null;
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var retryAfter = ParseRetryAfter(response) ?? TimeSpan.FromSeconds(60);
            suspensionReporter.Suspend(
                SuspensionKind.RateLimited,
                "Jikan API returned 429 Too Many Requests.",
                DateTime.UtcNow + retryAfter,
                isLiftable: true
            );
            throw new MetadataProviderUnavailableException(
                MalSources.Mal,
                "Jikan API rate limited the request (HTTP 429).",
                retryAfter
            );
        }

        if ((int)response.StatusCode >= 500)
        {
            var retryAfter = TimeSpan.FromSeconds(60);
            suspensionReporter.Suspend(
                SuspensionKind.ServerErrors,
                $"Jikan API returned HTTP {(int)response.StatusCode}.",
                DateTime.UtcNow + retryAfter,
                isLiftable: true
            );
            throw new MetadataProviderUnavailableException(
                MalSources.Mal,
                $"Jikan API returned HTTP {(int)response.StatusCode}.",
                retryAfter
            );
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(_jsonOptions, cancellationToken).ConfigureAwait(false);
    }

    private Uri BuildRequestUri(string relativePath)
    {
        var configured = configurationProvider.Load().JikanApiBaseUrl?.Trim();
        if (string.IsNullOrWhiteSpace(configured))
            configured = "https://api.jikan.moe/v4/";

        if (!configured.EndsWith('/'))
            configured += '/';

        var baseUri = new Uri(configured, UriKind.Absolute);
        return new Uri(baseUri, relativePath.TrimStart('/'));
    }

    private static TimeSpan? ParseRetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header is null)
            return null;

        if (header.Delta is { } delta && delta > TimeSpan.Zero)
            return delta;

        if (header.Date is { } date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
                return wait;
        }

        return null;
    }
}
