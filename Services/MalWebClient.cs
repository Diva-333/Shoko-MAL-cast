using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Shoko.Abstractions.Connectivity.Suspensions;
using Shoko.Abstractions.Metadata.Providers;

namespace Shoko.Plugin.Mal.Services;

/// <summary>
/// Typed HTTP client fetching metadata directly from <c>https://myanimelist.net/</c>.
/// </summary>
public sealed class MalWebClient(
    HttpClient httpClient,
    MalRateLimiter rateLimiter,
    ISuspensionReporter<MalSuspensionProvider> suspensionReporter,
    ILogger<MalWebClient> logger
)
{
    private const string BaseUrl = "https://myanimelist.net/";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public async Task<JikanAnimeFull?> GetAnimeFullAsync(int malId, CancellationToken cancellationToken = default)
    {
        var html = await GetStringAsync($"anime/{malId}", cancellationToken).ConfigureAwait(false);
        return html is null ? null : MalHtmlParser.ParseAnimePage(malId, html);
    }

    public async Task<(IReadOnlyList<JikanAnimeCharacterEntry> Characters, IReadOnlyList<JikanAnimeStaffEntry> Staff)> GetCharactersAndStaffAsync(
        int malId,
        CancellationToken cancellationToken = default
    )
    {
        var html = await GetStringAsync($"anime/{malId}/_/characters", cancellationToken).ConfigureAwait(false);
        return html is null ? ([], []) : MalHtmlParser.ParseCharactersAndStaffPage(html);
    }

    public async Task<JikanCharacterFull?> GetCharacterAsync(int characterId, CancellationToken cancellationToken = default)
    {
        var html = await GetStringAsync($"character/{characterId}", cancellationToken).ConfigureAwait(false);
        return html is null ? null : MalHtmlParser.ParseCharacterPage(characterId, html);
    }

    public async Task<JikanPersonFull?> GetPersonAsync(int personId, CancellationToken cancellationToken = default)
    {
        var html = await GetStringAsync($"people/{personId}", cancellationToken).ConfigureAwait(false);
        return html is null ? null : MalHtmlParser.ParsePersonPage(personId, html);
    }

    public async Task<(IReadOnlyList<JikanAnimeFull> Items, int TotalCount)> SearchAnimeAsync(
        string query,
        int limit = 10,
        CancellationToken cancellationToken = default
    )
    {
        var encoded = Uri.EscapeDataString(query);
        var response = await GetJsonAsync<MalPrefixSearchResponse>($"search/prefix.json?type=anime&keyword={encoded}&v=1", cancellationToken).ConfigureAwait(false);
        if (response?.Categories is null)
            return ([], 0);

        var items = response.Categories
            .Where(c => string.Equals(c.Type, "anime", StringComparison.OrdinalIgnoreCase))
            .SelectMany(c => c.Items)
            .Select(item =>
            {
                var (from, to) = MalMappingHelpers.TryParseMalAiredRange(item.Payload?.Aired);
                double? score = null;
                if (double.TryParse(item.Payload?.Score, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedScore))
                    score = parsedScore;

                return new JikanAnimeFull
                {
                    MalId = item.Id,
                    Url = item.Url ?? $"{BaseUrl}anime/{item.Id}",
                    Title = item.Name,
                    Type = item.Payload?.MediaType,
                    Status = item.Payload?.Status,
                    Year = item.Payload?.StartYear ?? from?.Year,
                    Score = score,
                    Images = string.IsNullOrWhiteSpace(item.ImageUrl)
                        ? null
                        : new JikanImages { Jpg = new JikanImageSet { ImageUrl = item.ImageUrl } },
                    Aired = from is not null || to is not null
                        ? new JikanAired
                        {
                            Prop = new JikanAiredProp
                            {
                                From = from is { } f ? new JikanDateParts { Year = f.Year, Month = f.Month, Day = f.Day } : null,
                                To = to is { } t ? new JikanDateParts { Year = t.Year, Month = t.Month, Day = t.Day } : null,
                            },
                        }
                        : null,
                };
            })
            .ToList();

        var total = items.Count;
        return (limit > 0 ? items.Take(limit).ToList() : items, total);
    }

    private async Task<string?> GetStringAsync(string relativePath, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(relativePath, cancellationToken).ConfigureAwait(false);
        if (response is null)
            return null;

        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<T?> GetJsonAsync<T>(string relativePath, CancellationToken cancellationToken) where T : class
    {
        using var response = await SendAsync(relativePath, cancellationToken).ConfigureAwait(false);
        if (response is null)
            return null;

        return await response.Content.ReadFromJsonAsync<T>(_jsonOptions, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage?> SendAsync(string relativePath, CancellationToken cancellationToken)
    {
        if (rateLimiter.GetRemainingSuspension() is { } suspendedRemaining)
        {
            throw new MetadataProviderUnavailableException(
                MalSources.Mal,
                "MyAnimeList requests are temporarily suspended due to rate limiting.",
                suspendedRemaining
            );
        }

        await rateLimiter.WaitAsync(cancellationToken).ConfigureAwait(false);

        var uri = new Uri(new Uri(BaseUrl), relativePath.TrimStart('/'));
        var response = await httpClient.GetAsync(uri, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogDebug("MyAnimeList returned 404 for {Uri}.", uri);
            response.Dispose();
            return null;
        }

        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden)
        {
            var retryAfter = ParseRetryAfter(response) ?? TimeSpan.FromSeconds(60);
            var code = (int)response.StatusCode;
            response.Dispose();
            var untilUtc = DateTime.UtcNow + retryAfter;
            rateLimiter.NotifySuspended(untilUtc);
            suspensionReporter.Suspend(
                SuspensionKind.RateLimited,
                $"MyAnimeList returned HTTP {code}.",
                untilUtc,
                isLiftable: true
            );
            throw new MetadataProviderUnavailableException(
                MalSources.Mal,
                $"MyAnimeList rate limited or blocked the request (HTTP {code}).",
                retryAfter
            );
        }

        if ((int)response.StatusCode >= 500)
        {
            var retryAfter = TimeSpan.FromSeconds(60);
            var code = (int)response.StatusCode;
            response.Dispose();
            var untilUtc = DateTime.UtcNow + retryAfter;
            rateLimiter.NotifySuspended(untilUtc);
            suspensionReporter.Suspend(
                SuspensionKind.ServerErrors,
                $"MyAnimeList returned HTTP {code}.",
                untilUtc,
                isLiftable: true
            );
            throw new MetadataProviderUnavailableException(
                MalSources.Mal,
                $"MyAnimeList returned HTTP {code}.",
                retryAfter
            );
        }

        response.EnsureSuccessStatusCode();
        return response;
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

    private sealed record MalPrefixSearchResponse
    {
        [JsonPropertyName("categories")]
        public List<MalPrefixSearchCategory>? Categories { get; init; }
    }

    private sealed record MalPrefixSearchCategory
    {
        [JsonPropertyName("type")]
        public string? Type { get; init; }

        [JsonPropertyName("items")]
        public List<MalPrefixSearchItem> Items { get; init; } = [];
    }

    private sealed record MalPrefixSearchItem
    {
        [JsonPropertyName("id")]
        public int Id { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("url")]
        public string? Url { get; init; }

        [JsonPropertyName("image_url")]
        public string? ImageUrl { get; init; }

        [JsonPropertyName("payload")]
        public MalPrefixSearchPayload? Payload { get; init; }
    }

    private sealed record MalPrefixSearchPayload
    {
        [JsonPropertyName("media_type")]
        public string? MediaType { get; init; }

        [JsonPropertyName("start_year")]
        public int? StartYear { get; init; }

        [JsonPropertyName("aired")]
        public string? Aired { get; init; }

        [JsonPropertyName("score")]
        public string? Score { get; init; }

        [JsonPropertyName("status")]
        public string? Status { get; init; }
    }
}
