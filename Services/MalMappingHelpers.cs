using System.Globalization;
using System.Text.RegularExpressions;
using Shoko.Abstractions.Extensions;
using Shoko.Abstractions.Metadata;
using Shoko.Abstractions.Metadata.Enums;
using Shoko.Abstractions.Metadata.Stub;

namespace Shoko.Plugin.Mal.Services;

/// <summary>
/// Pure mapping and normalization helpers between Jikan v4 DTOs and Shoko abstractions.
/// </summary>
public static partial class MalMappingHelpers
{
    private const string HttpsCdnPrefix = "https://cdn.myanimelist.net/";
    private const string HttpCdnPrefix = "http://cdn.myanimelist.net/";
    private const int MaxResourceIdLength = 128;

    [GeneratedRegex(@"^r/\d+x\d+/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ResizePrefixRegex();

    private static readonly string[] _malDateFormats =
    [
        "MMM d, yyyy",
        "MMMM d, yyyy",
        "MMM dd, yyyy",
        "yyyy-MM-dd",
    ];

    private static readonly string[] _malMonthYearFormats =
    [
        "MMM yyyy",
        "MMMM yyyy",
    ];

    private static readonly Dictionary<string, string> _languageMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Japanese"] = "ja",
        ["English"] = "en",
        ["French"] = "fr",
        ["German"] = "de",
        ["Spanish"] = "es",
        ["Italian"] = "it",
        ["Portuguese (BR)"] = "pt-BR",
        ["Portuguese"] = "pt",
        ["Korean"] = "ko",
        ["Mandarin"] = "zh",
        ["Cantonese"] = "yue",
        ["Russian"] = "ru",
        ["Polish"] = "pl",
        ["Arabic"] = "ar",
        ["Hebrew"] = "he",
        ["Hungarian"] = "hu",
        ["Indonesian"] = "id",
        ["Thai"] = "th",
        ["Turkish"] = "tr",
        ["Vietnamese"] = "vi",
        ["Tagalog"] = "tl",
        ["Filipino"] = "tl",
    };

    /// <summary>
    /// Extracts the relative resource ID under <c>https://cdn.myanimelist.net/images/</c>,
    /// stripping any resize prefix (<c>/r/WxH/</c>) and query strings, and rejecting
    /// placeholders or overlong values.
    /// </summary>
    public static string? ExtractImageResourceId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var trimmed = url.Trim();
        if (trimmed.Contains("questionmark", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("/img/sp/icon/", StringComparison.OrdinalIgnoreCase))
            return null;

        string? afterHost = null;
        if (trimmed.StartsWith(HttpsCdnPrefix, StringComparison.OrdinalIgnoreCase))
            afterHost = trimmed[HttpsCdnPrefix.Length..];
        else if (trimmed.StartsWith(HttpCdnPrefix, StringComparison.OrdinalIgnoreCase))
            afterHost = trimmed[HttpCdnPrefix.Length..];

        if (string.IsNullOrWhiteSpace(afterHost))
            return null;

        var queryIndex = afterHost.IndexOfAny(['?', '#']);
        if (queryIndex >= 0)
            afterHost = afterHost[..queryIndex];

        afterHost = afterHost.Trim().TrimStart('/');
        afterHost = ResizePrefixRegex().Replace(afterHost, string.Empty);

        const string imagesPrefix = "images/";
        if (!afterHost.StartsWith(imagesPrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var relative = afterHost[imagesPrefix.Length..].TrimStart('/');
        if (relative.Length is 0 or > MaxResourceIdLength)
            return null;

        if (relative.Contains("questionmark", StringComparison.OrdinalIgnoreCase))
            return null;

        return relative;
    }

    /// <summary>
    /// Picks the best image resource ID from a Jikan images object.
    /// </summary>
    public static string? PickImageResourceId(JikanImages? images)
    {
        if (images is null)
            return null;

        return ExtractImageResourceId(images.Jpg?.LargeImageUrl)
               ?? ExtractImageResourceId(images.Jpg?.ImageUrl)
               ?? ExtractImageResourceId(images.Webp?.LargeImageUrl)
               ?? ExtractImageResourceId(images.Webp?.ImageUrl);
    }

    /// <summary>
    /// Optionally normalizes MAL <c>"Last, First"</c> names to <c>"First Last"</c>.
    /// Names with zero or multiple commas are left unchanged (apart from trimming).
    /// </summary>
    public static string NormalizeName(string? name, bool normalizeCommaNames)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var trimmed = name.Trim();
        if (!normalizeCommaNames)
            return trimmed;

        var firstComma = trimmed.IndexOf(',');
        if (firstComma <= 0 || firstComma == trimmed.Length - 1)
            return trimmed;

        // Only flip when there is exactly one comma.
        if (trimmed.IndexOf(',', firstComma + 1) >= 0)
            return trimmed;

        var last = trimmed[..firstComma].Trim();
        var first = trimmed[(firstComma + 1)..].Trim();
        if (last.Length == 0 || first.Length == 0)
            return trimmed;

        return $"{first} {last}";
    }

    /// <summary>
    /// Maps a Jikan voice actor language label to an ISO language code.
    /// </summary>
    public static string? MapLanguageCode(string? jikanLanguage)
    {
        if (string.IsNullOrWhiteSpace(jikanLanguage))
            return null;

        var trimmed = jikanLanguage.Trim();
        if (_languageMap.TryGetValue(trimmed, out var code))
            return code;

        if (trimmed.TryGetTitleLanguage(out var titleLanguage))
            return titleLanguage.GetString();

        return null;
    }

    /// <summary>
    /// Maps a MAL character role string to <see cref="CastRoleType"/>.
    /// </summary>
    public static CastRoleType MapCastRoleType(string? role)
        => role?.Trim().ToLowerInvariant() switch
        {
            "main" => CastRoleType.MainCharacter,
            "supporting" => CastRoleType.MinorCharacter,
            _ => CastRoleType.None,
        };

    /// <summary>
    /// Maps a MAL staff position string to <see cref="CrewRoleType"/>.
    /// </summary>
    public static CrewRoleType MapCrewRoleType(string? position)
    {
        if (string.IsNullOrWhiteSpace(position))
            return CrewRoleType.None;

        var normalized = position.Trim();
        return normalized.ToLowerInvariant() switch
        {
            "director" => CrewRoleType.Director,
            "producer" or "executive producer" => CrewRoleType.Producer,
            "series composition" => CrewRoleType.SeriesComposer,
            "character design" => CrewRoleType.CharacterDesign,
            "music" => CrewRoleType.Music,
            "original creator" => CrewRoleType.SourceWork,
            _ => CrewRoleType.None,
        };
    }

    /// <summary>
    /// Maps a Jikan anime type string to <see cref="AnimeType"/>.
    /// </summary>
    public static AnimeType MapAnimeType(string? type)
        => type?.Trim().ToLowerInvariant() switch
        {
            "tv" => AnimeType.TV,
            "movie" => AnimeType.Movie,
            "ova" => AnimeType.OVA,
            "special" or "tv special" => AnimeType.TVSpecial,
            "ona" => AnimeType.Web,
            "music" => AnimeType.MusicVideo,
            "cm" or "pv" => AnimeType.Other,
            _ => AnimeType.Unknown,
        };

    /// <summary>
    /// Maps a Jikan airing status string to <see cref="ReleaseStatus"/>.
    /// </summary>
    public static ReleaseStatus MapReleaseStatus(string? status)
        => status?.Trim().ToLowerInvariant() switch
        {
            "finished airing" => ReleaseStatus.Finished,
            "currently airing" => ReleaseStatus.Releasing,
            "not yet aired" => ReleaseStatus.NotYetReleased,
            _ => ReleaseStatus.Unknown,
        };

    /// <summary>
    /// Maps a Jikan source material string to <see cref="SourceMaterial"/>.
    /// </summary>
    public static SourceMaterial MapSourceMaterial(string? source)
        => source?.Trim().ToLowerInvariant() switch
        {
            "original" => SourceMaterial.Original,
            "manga" => SourceMaterial.Manga,
            "4-koma manga" or "web manga" => SourceMaterial.Manga,
            "light novel" => SourceMaterial.LightNovel,
            "web novel" => SourceMaterial.WebNovel,
            "visual novel" => SourceMaterial.VisualNovel,
            "game" or "card game" => SourceMaterial.VideoGame,
            "novel" => SourceMaterial.Novel,
            "music" or "radio" or "mixed media" => SourceMaterial.MultimediaProject,
            "picture book" or "book" => SourceMaterial.PictureBook,
            "other" => SourceMaterial.Other,
            "unknown" or null or "" => SourceMaterial.Unknown,
            _ => SourceMaterial.Other,
        };

    /// <summary>
    /// Parses a MAL "Aired:" string such as <c>"Apr 5, 2006 to Mar 28, 2007"</c>,
    /// <c>"Apr 5, 2006 to ?"</c>, <c>"Apr 2006"</c>, or <c>"2006"</c>.
    /// </summary>
    public static (PartialDateOnly? From, PartialDateOnly? To) TryParseMalAiredRange(string? airedText)
    {
        if (string.IsNullOrWhiteSpace(airedText))
            return (null, null);

        var parts = airedText.Split(" to ", 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var from = parts.Length >= 1 ? TryParseMalDate(parts[0]) : null;
        var to = parts.Length >= 2 ? TryParseMalDate(parts[1]) : null;
        return (from, to);
    }

    private static PartialDateOnly? TryParseMalDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var trimmed = text.Trim();
        if (trimmed is "?" or "Not available" || trimmed.Contains('?'))
            return null;

        if (DateTime.TryParseExact(trimmed, _malDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var full))
            return new PartialDateOnly(full.Year, full.Month, full.Day);

        if (DateTime.TryParseExact(trimmed, _malMonthYearFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var monthYear))
            return new PartialDateOnly(monthYear.Year, monthYear.Month);

        if (trimmed.Length == 4 && int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is >= 1 and <= 9999)
            return new PartialDateOnly(year);

        return TryParsePartialDate(trimmed);
    }

    /// <summary>
    /// Parses a Jikan date-parts object or ISO timestamp string into a <see cref="PartialDateOnly"/>.
    /// </summary>
    public static PartialDateOnly? TryParsePartialDate(JikanDateParts? parts, string? isoFallback = null)
    {
        if (parts?.Year is >= 1 and <= 9999)
        {
            var month = parts.Month is >= 1 and <= 12 ? parts.Month : null;
            int? day = null;
            if (month.HasValue && parts.Day is >= 1 and <= 31)
            {
                var maxDay = DateTime.DaysInMonth(parts.Year.Value, month.Value);
                if (parts.Day.Value <= maxDay)
                    day = parts.Day.Value;
            }

            return new PartialDateOnly(parts.Year.Value, month, day);
        }

        return TryParsePartialDate(isoFallback);
    }

    /// <summary>
    /// Parses an ISO timestamp or date string into a <see cref="PartialDateOnly"/>.
    /// </summary>
    public static PartialDateOnly? TryParsePartialDate(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso))
            return null;

        if (DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
            return new PartialDateOnly(dto.Year, dto.Month, dto.Day);

        return null;
    }

    /// <summary>
    /// Parses an ISO timestamp or date string into a <see cref="FuzzyDateOnly"/>.
    /// </summary>
    public static FuzzyDateOnly? TryParseFuzzyDate(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso))
            return null;

        if (DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
            return new FuzzyDateOnly(dto.Year, dto.Month, dto.Day);

        return null;
    }

    /// <summary>
    /// Selects characters keeping both Main and Supporting, ordering Main before
    /// Supporting (preserving original order inside each group), and applying
    /// <paramref name="maxCharacters"/> (<c>0</c> = unlimited).
    /// </summary>
    public static IReadOnlyList<JikanAnimeCharacterEntry> SelectCharacters(
        IReadOnlyList<JikanAnimeCharacterEntry> entries,
        int maxCharacters
    )
    {
        var ordered = entries
            .Where(e => e.Character is { MalId: > 0 })
            .OrderBy(e => MapCastRoleType(e.Role) switch
            {
                CastRoleType.MainCharacter => 0,
                CastRoleType.MinorCharacter => 1,
                _ => 2,
            });

        return maxCharacters > 0
            ? ordered.Take(maxCharacters).ToList()
            : ordered.ToList();
    }

    /// <summary>
    /// Builds Shoko <see cref="ITitle"/> entries for a MAL anime.
    /// </summary>
    public static IReadOnlyList<ITitle> BuildSeriesTitles(JikanAnimeFull anime)
    {
        var titles = new List<ITitle>();
        var seen = new HashSet<(TitleType Type, string LanguageCode, string Value)>();

        void Add(string? value, TitleType type, TitleLanguage language, string languageCode)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            var trimmed = value.Trim();
            if (!seen.Add((type, languageCode, trimmed)))
                return;

            titles.Add(new TitleStub
            {
                Source = MalSources.Mal,
                Type = type,
                Language = language,
                LanguageCode = languageCode,
                Value = trimmed,
            });
        }

        if (!string.IsNullOrWhiteSpace(anime.Title))
            Add(anime.Title, TitleType.Main, TitleLanguage.Romaji, "x-jat");

        if (!string.IsNullOrWhiteSpace(anime.TitleEnglish))
            Add(anime.TitleEnglish, TitleType.Official, TitleLanguage.English, "en");

        if (!string.IsNullOrWhiteSpace(anime.TitleJapanese))
            Add(anime.TitleJapanese, TitleType.Official, TitleLanguage.Japanese, "ja");

        foreach (var entry in anime.Titles)
        {
            if (string.IsNullOrWhiteSpace(entry.Title))
                continue;

            var type = entry.Type?.Trim().ToLowerInvariant() switch
            {
                "default" => TitleType.Main,
                "english" or "japanese" or "french" or "german" or "spanish" => TitleType.Official,
                "synonym" => TitleType.Synonym,
                _ => TitleType.Synonym,
            };

            var (language, languageCode) = entry.Type?.Trim().ToLowerInvariant() switch
            {
                "default" => (TitleLanguage.Romaji, "x-jat"),
                "english" => (TitleLanguage.English, "en"),
                "japanese" => (TitleLanguage.Japanese, "ja"),
                "french" => (TitleLanguage.French, "fr"),
                "german" => (TitleLanguage.German, "de"),
                "spanish" => (TitleLanguage.Spanish, "es"),
                _ => (TitleLanguage.Unknown, "und"),
            };

            Add(entry.Title, type, language, languageCode);
        }

        return titles;
    }

    /// <summary>
    /// Builds Shoko <see cref="ITitle"/> entries for a character or creator.
    /// </summary>
    public static IReadOnlyList<ITitle> BuildPersonTitles(
        string? primaryName,
        string? nativeName,
        IEnumerable<string>? alternateNames,
        bool normalizeCommaNames
    )
    {
        var titles = new List<ITitle>();
        var seen = new HashSet<(TitleType Type, string LanguageCode, string Value)>();

        void Add(string? value, TitleType type, TitleLanguage language, string languageCode)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            var trimmed = value.Trim();
            if (!seen.Add((type, languageCode, trimmed)))
                return;

            titles.Add(new TitleStub
            {
                Source = MalSources.Mal,
                Type = type,
                Language = language,
                LanguageCode = languageCode,
                Value = trimmed,
            });
        }

        var normalizedPrimary = NormalizeName(primaryName, normalizeCommaNames);
        if (!string.IsNullOrWhiteSpace(normalizedPrimary))
            Add(normalizedPrimary, TitleType.Main, TitleLanguage.English, "en");

        if (!string.IsNullOrWhiteSpace(nativeName))
            Add(nativeName, TitleType.Official, TitleLanguage.Japanese, "ja");

        if (alternateNames is not null)
        {
            foreach (var alt in alternateNames)
            {
                var normalizedAlt = NormalizeName(alt, normalizeCommaNames);
                if (!string.IsNullOrWhiteSpace(normalizedAlt))
                    Add(normalizedAlt, TitleType.Synonym, TitleLanguage.Unknown, "und");
            }
        }

        return titles;
    }

    /// <summary>
    /// Cleans theme strings (trims whitespace, removes blank entries).
    /// </summary>
    public static IReadOnlyList<string> CleanThemes(IEnumerable<string>? themes)
        => themes is null
            ? []
            : themes
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToList();
}
