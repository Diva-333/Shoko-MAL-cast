using System.Text.Json.Serialization;

namespace Shoko.Plugin.Mal.Services;

public sealed record JikanResponse<T>
{
    [JsonPropertyName("data")]
    public T? Data { get; init; }
}

public sealed record JikanListResponse<T>
{
    [JsonPropertyName("data")]
    public List<T> Data { get; init; } = [];

    [JsonPropertyName("pagination")]
    public JikanPagination? Pagination { get; init; }
}

public sealed record JikanPagination
{
    [JsonPropertyName("last_visible_page")]
    public int LastVisiblePage { get; init; }

    [JsonPropertyName("has_next_page")]
    public bool HasNextPage { get; init; }

    [JsonPropertyName("current_page")]
    public int CurrentPage { get; init; }

    [JsonPropertyName("items")]
    public JikanPaginationItems? Items { get; init; }
}

public sealed record JikanPaginationItems
{
    [JsonPropertyName("count")]
    public int Count { get; init; }

    [JsonPropertyName("total")]
    public int Total { get; init; }

    [JsonPropertyName("per_page")]
    public int PerPage { get; init; }
}

public sealed record JikanImages
{
    [JsonPropertyName("jpg")]
    public JikanImageSet? Jpg { get; init; }

    [JsonPropertyName("webp")]
    public JikanImageSet? Webp { get; init; }
}

public sealed record JikanImageSet
{
    [JsonPropertyName("image_url")]
    public string? ImageUrl { get; init; }

    [JsonPropertyName("small_image_url")]
    public string? SmallImageUrl { get; init; }

    [JsonPropertyName("large_image_url")]
    public string? LargeImageUrl { get; init; }
}

public sealed record JikanTitleEntry
{
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }
}

public sealed record JikanAired
{
    [JsonPropertyName("from")]
    public string? From { get; init; }

    [JsonPropertyName("to")]
    public string? To { get; init; }

    [JsonPropertyName("prop")]
    public JikanAiredProp? Prop { get; init; }
}

public sealed record JikanAiredProp
{
    [JsonPropertyName("from")]
    public JikanDateParts? From { get; init; }

    [JsonPropertyName("to")]
    public JikanDateParts? To { get; init; }
}

public sealed record JikanDateParts
{
    [JsonPropertyName("day")]
    public int? Day { get; init; }

    [JsonPropertyName("month")]
    public int? Month { get; init; }

    [JsonPropertyName("year")]
    public int? Year { get; init; }
}

public sealed record JikanTheme
{
    [JsonPropertyName("openings")]
    public List<string> Openings { get; init; } = [];

    [JsonPropertyName("endings")]
    public List<string> Endings { get; init; } = [];
}

public sealed record JikanNamedUrl
{
    [JsonPropertyName("mal_id")]
    public int MalId { get; init; }

    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }
}

public sealed record JikanExternalLink
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }
}

public sealed record JikanAnimeFull
{
    [JsonPropertyName("mal_id")]
    public int MalId { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("images")]
    public JikanImages? Images { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("title_english")]
    public string? TitleEnglish { get; init; }

    [JsonPropertyName("title_japanese")]
    public string? TitleJapanese { get; init; }

    [JsonPropertyName("titles")]
    public List<JikanTitleEntry> Titles { get; init; } = [];

    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("source")]
    public string? Source { get; init; }

    [JsonPropertyName("episodes")]
    public int? Episodes { get; init; }

    [JsonPropertyName("status")]
    public string? Status { get; init; }

    [JsonPropertyName("aired")]
    public JikanAired? Aired { get; init; }

    [JsonPropertyName("rating")]
    public string? Rating { get; init; }

    [JsonPropertyName("score")]
    public double? Score { get; init; }

    [JsonPropertyName("scored_by")]
    public int? ScoredBy { get; init; }

    [JsonPropertyName("popularity")]
    public int? Popularity { get; init; }

    [JsonPropertyName("favorites")]
    public int? Favorites { get; init; }

    [JsonPropertyName("synopsis")]
    public string? Synopsis { get; init; }

    [JsonPropertyName("season")]
    public string? Season { get; init; }

    [JsonPropertyName("year")]
    public int? Year { get; init; }

    [JsonPropertyName("theme")]
    public JikanTheme? Theme { get; init; }

    [JsonPropertyName("external")]
    public List<JikanExternalLink> External { get; init; } = [];

    [JsonPropertyName("studios")]
    public List<JikanNamedUrl> Studios { get; init; } = [];

    [JsonPropertyName("genres")]
    public List<JikanNamedUrl> Genres { get; init; } = [];
}

public sealed record JikanCharacterRef
{
    [JsonPropertyName("mal_id")]
    public int MalId { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("images")]
    public JikanImages? Images { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}

public sealed record JikanPersonRef
{
    [JsonPropertyName("mal_id")]
    public int MalId { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("images")]
    public JikanImages? Images { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}

public sealed record JikanVoiceActorEntry
{
    [JsonPropertyName("person")]
    public JikanPersonRef? Person { get; init; }

    [JsonPropertyName("language")]
    public string? Language { get; init; }
}

public sealed record JikanAnimeCharacterEntry
{
    [JsonPropertyName("character")]
    public JikanCharacterRef? Character { get; init; }

    [JsonPropertyName("role")]
    public string? Role { get; init; }

    [JsonPropertyName("favorites")]
    public int? Favorites { get; init; }

    [JsonPropertyName("voice_actors")]
    public List<JikanVoiceActorEntry> VoiceActors { get; init; } = [];
}

public sealed record JikanAnimeStaffEntry
{
    [JsonPropertyName("person")]
    public JikanPersonRef? Person { get; init; }

    [JsonPropertyName("positions")]
    public List<string> Positions { get; init; } = [];
}

public sealed record JikanCharacterFull
{
    [JsonPropertyName("mal_id")]
    public int MalId { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("images")]
    public JikanImages? Images { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("name_kanji")]
    public string? NameKanji { get; init; }

    [JsonPropertyName("nicknames")]
    public List<string> Nicknames { get; init; } = [];

    [JsonPropertyName("favorites")]
    public int? Favorites { get; init; }

    [JsonPropertyName("about")]
    public string? About { get; init; }
}

public sealed record JikanPersonFull
{
    [JsonPropertyName("mal_id")]
    public int MalId { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("images")]
    public JikanImages? Images { get; init; }

    [JsonPropertyName("website_url")]
    public string? WebsiteUrl { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("given_name")]
    public string? GivenName { get; init; }

    [JsonPropertyName("family_name")]
    public string? FamilyName { get; init; }

    [JsonPropertyName("alternate_names")]
    public List<string> AlternateNames { get; init; } = [];

    [JsonPropertyName("birthday")]
    public string? Birthday { get; init; }

    [JsonPropertyName("favorites")]
    public int? Favorites { get; init; }

    [JsonPropertyName("about")]
    public string? About { get; init; }
}
