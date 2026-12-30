using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Shoko.Plugin.Mal.Services;

/// <summary>
/// Zero-dependency HTML parser for MyAnimeList anime, characters/staff, character,
/// and people pages, mapping directly into the existing <see cref="JikanAnimeFull"/>
/// and related DTOs.
/// </summary>
public static partial class MalHtmlParser
{
    private static readonly string[] _emptyThemeMarkers =
    [
        "No opening themes have been added to this title.",
        "No ending themes have been added to this title.",
        "No themes have been added to this title.",
    ];

    #region Regexes

    [GeneratedRegex(@"<h1[^>]*class=""[^""]*title-name[^""]*""[^>]*>([\s\S]*?)</h1>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TitleNameRegex();

    [GeneratedRegex(@"<p[^>]*itemprop=""description""[^>]*>([\s\S]*?)</p>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SynopsisRegex();

    [GeneratedRegex(@"<img[^>]*itemprop=""image""[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PosterImgTagRegex();

    [GeneratedRegex(@"(?:data-src|src)=""([^""]+)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImgSrcAttrRegex();

    [GeneratedRegex(@"https?://cdn\.myanimelist\.net/(?:r/\d+x\d+/)?images/anime/[^""'\s>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnyAnimePosterUrlRegex();

    [GeneratedRegex(@"https?://cdn\.myanimelist\.net/(?:r/\d+x\d+/)?images/characters/[^""'\s>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnyCharacterImageUrlRegex();

    [GeneratedRegex(@"https?://cdn\.myanimelist\.net/(?:r/\d+x\d+/)?images/voiceactors/[^""'\s>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnyPersonImageUrlRegex();

    [GeneratedRegex(@"<div[^>]*class=""spaceit_pad[^""]*""[^>]*>\s*<span[^>]*class=""dark_text""[^>]*>([^<]+?):?</span>([\s\S]*?)</div>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SidebarFieldRegex();

    [GeneratedRegex(@"<span[^>]*itemprop=""ratingValue""[^>]*>([\d.]+)</span>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RatingValueRegex();

    [GeneratedRegex(@"<span[^>]*itemprop=""ratingCount""[^>]*>(\d+)</span>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RatingCountRegex();

    [GeneratedRegex(@"<span[^>]*itemprop=""genre""[^>]*>([^<]+)</span>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GenreSpanRegex();

    [GeneratedRegex(@"<a[^>]*href=""([^""]+)""[^>]*>[\s\S]*?<div[^>]*class=""caption""[^>]*>([\s\S]*?)</div>[\s\S]*?</a>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExternalLinkItemRegex();

    [GeneratedRegex(@"<div[^>]*class=""theme-songs js-theme-songs (?:opnening|opening)""[^>]*>[\s\S]*?<table[^>]*width=""100%""[^>]*>([\s\S]*?)</table>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OpeningThemeBlockRegex();

    [GeneratedRegex(@"<div[^>]*class=""theme-songs js-theme-songs ending""[^>]*>[\s\S]*?<table[^>]*width=""100%""[^>]*>([\s\S]*?)</table>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EndingThemeBlockRegex();

    [GeneratedRegex(@"<td[^>]*width=""84%""[^>]*>([\s\S]*?)</td>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ThemeSongCellRegex();

    [GeneratedRegex(@"<input\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InputTagRegex();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BrTagRegex();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex AnyTagRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"<h2[^>]*class=""h2_overwrite""[^>]*>\s*Staff\s*</h2>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StaffHeaderRegex();

    [GeneratedRegex(@"<table[^>]*class=""[^""]*js-anime-character-table[^""]*""[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterTableStartRegex();

    [GeneratedRegex(@"href=""https?://myanimelist\.net/character/(\d+)(?:/[^""]*)?""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterLinkIdRegex();

    [GeneratedRegex(@"<h3[^>]*class=""h3_character_name""[^>]*>([\s\S]*?)</h3>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterNameRegex();

    [GeneratedRegex(@"<div[^>]*class=""spaceit_pad""[^>]*>\s*(Main|Supporting)(?:&nbsp;|\s)*</div>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterRoleRegex();

    [GeneratedRegex(@"<div[^>]*class=""js-chara-roll-and-name""[^>]*>\s*([ms])_", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterRoleFallbackRegex();

    [GeneratedRegex(@"<div[^>]*class=""js-anime-character-favorites""[^>]*>\s*(\d+)\s*</div>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterFavoritesRegex();

    [GeneratedRegex(@"<tr[^>]*class=""js-anime-character-va-lang""[^>]*>([\s\S]*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VoiceActorRowRegex();

    [GeneratedRegex(@"<a[^>]*href=""https?://myanimelist\.net/people/(\d+)(?:/[^""]*)?""[^>]*>([^<]+)</a>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PersonTextLinkRegex();

    [GeneratedRegex(@"<div[^>]*class=""spaceit_pad js-anime-character-language""[^>]*>([\s\S]*?)</div>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VoiceActorLanguageRegex();

    [GeneratedRegex(@"<table[^>]*>([\s\S]*?)</table>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TableBlockRegex();

    [GeneratedRegex(@"<small>([\s\S]*?)</small>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SmallTagRegex();

    [GeneratedRegex(@"<h2[^>]*class=""normal_header""[^>]*>([\s\S]*?)</h2>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NormalHeaderRegex();

    [GeneratedRegex(@"<span[^>]*class=""dark_text""[^>]*>([^<]+?):?</span>\s*([^<\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InlineDarkTextFieldRegex();

    [GeneratedRegex(@"<a[^>]*href=""(https?://[^""]+)""[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnchorHrefRegex();

    [GeneratedRegex(@"Member Favorites:\s*([\d,]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MemberFavoritesRegex();

    [GeneratedRegex(@"<div[^>]*class=""external_links""[^>]*>([\s\S]*?)</div>\s*(?:<br|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExternalLinksSectionRegex();

    [GeneratedRegex(@"^(winter|spring|summer|fall)\s+(\d{4})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PremieredRegex();

    [GeneratedRegex(@"(\d[\d,]*)")]
    private static partial Regex IntegerRegex();

    #endregion

    /// <summary>
    /// Parses a MyAnimeList anime details page (<c>https://myanimelist.net/anime/{id}</c>).
    /// </summary>
    public static JikanAnimeFull ParseAnimePage(int malId, string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return new JikanAnimeFull { MalId = malId, Url = $"https://myanimelist.net/anime/{malId}" };

        var title = CleanText(TitleNameRegex().Match(html).Groups[1].Value);

        var fields = ParseSidebarFields(html);
        var titleEnglish = GetField(fields, "English");
        var titleJapanese = GetField(fields, "Japanese");
        var synonyms = GetField(fields, "Synonyms");

        var titles = new List<JikanTitleEntry>();
        if (!string.IsNullOrWhiteSpace(title))
            titles.Add(new JikanTitleEntry { Type = "Default", Title = title });
        if (!string.IsNullOrWhiteSpace(titleEnglish))
            titles.Add(new JikanTitleEntry { Type = "English", Title = titleEnglish });
        if (!string.IsNullOrWhiteSpace(titleJapanese))
            titles.Add(new JikanTitleEntry { Type = "Japanese", Title = titleJapanese });
        if (!string.IsNullOrWhiteSpace(synonyms))
        {
            foreach (var syn in synonyms.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                titles.Add(new JikanTitleEntry { Type = "Synonym", Title = syn });
        }

        string? posterUrl = null;
        var posterImgMatch = PosterImgTagRegex().Match(html);
        if (posterImgMatch.Success)
        {
            var srcMatch = ImgSrcAttrRegex().Match(posterImgMatch.Value);
            if (srcMatch.Success)
                posterUrl = WebUtility.HtmlDecode(srcMatch.Groups[1].Value.Trim());
        }

        if (string.IsNullOrWhiteSpace(posterUrl))
        {
            var fallback = AnyAnimePosterUrlRegex().Match(html);
            if (fallback.Success)
                posterUrl = fallback.Value;
        }

        var type = GetField(fields, "Type");
        var episodes = ParseInt(GetField(fields, "Episodes"));
        var status = GetField(fields, "Status");
        var airedText = GetField(fields, "Aired");
        var (airedFrom, airedTo) = MalMappingHelpers.TryParseMalAiredRange(airedText);

        string? season = null;
        int? year = null;
        var premiered = GetField(fields, "Premiered");
        if (!string.IsNullOrWhiteSpace(premiered))
        {
            var premMatch = PremieredRegex().Match(premiered);
            if (premMatch.Success)
            {
                season = premMatch.Groups[1].Value.ToLowerInvariant();
                year = int.Parse(premMatch.Groups[2].Value, CultureInfo.InvariantCulture);
            }
        }

        year ??= airedFrom?.Year;

        var source = GetField(fields, "Source");
        var rating = GetField(fields, "Rating");
        var popularity = ParseInt(GetField(fields, "Popularity"));
        var favorites = ParseInt(GetField(fields, "Favorites"));

        double? score = null;
        var scoreMatch = RatingValueRegex().Match(html);
        if (scoreMatch.Success &&
            double.TryParse(scoreMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedScore))
        {
            score = parsedScore;
        }

        int? scoredBy = null;
        var countMatch = RatingCountRegex().Match(html);
        if (countMatch.Success &&
            int.TryParse(countMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedCount))
        {
            scoredBy = parsedCount;
        }

        string? synopsis = null;
        var synopsisMatch = SynopsisRegex().Match(html);
        if (synopsisMatch.Success)
        {
            var rawSynopsis = synopsisMatch.Groups[1].Value;
            rawSynopsis = BrTagRegex().Replace(rawSynopsis, "\n");
            rawSynopsis = AnyTagRegex().Replace(rawSynopsis, string.Empty);
            rawSynopsis = WebUtility.HtmlDecode(rawSynopsis);
            rawSynopsis = rawSynopsis.Replace("\r\n", "\n").Trim();
            if (rawSynopsis.Length > 0 && !rawSynopsis.StartsWith("No synopsis information", StringComparison.OrdinalIgnoreCase))
                synopsis = rawSynopsis;
        }

        var genres = new List<JikanNamedUrl>();
        var seenGenres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match gm in GenreSpanRegex().Matches(html))
        {
            var name = CleanText(gm.Groups[1].Value);
            if (!string.IsNullOrWhiteSpace(name) && seenGenres.Add(name))
                genres.Add(new JikanNamedUrl { Name = name });
        }

        var external = ParseExternalLinks(html);
        var openings = ParseThemeBlock(OpeningThemeBlockRegex().Match(html));
        var endings = ParseThemeBlock(EndingThemeBlockRegex().Match(html));

        return new JikanAnimeFull
        {
            MalId = malId,
            Url = $"https://myanimelist.net/anime/{malId}",
            Images = BuildImages(posterUrl),
            Title = NullIfWhiteSpace(title),
            TitleEnglish = NullIfWhiteSpace(titleEnglish),
            TitleJapanese = NullIfWhiteSpace(titleJapanese),
            Titles = titles,
            Type = NullIfWhiteSpace(type),
            Source = NullIfWhiteSpace(source),
            Episodes = episodes,
            Status = NullIfWhiteSpace(status),
            Aired = airedFrom is not null || airedTo is not null
                ? new JikanAired
                {
                    Prop = new JikanAiredProp
                    {
                        From = airedFrom is { } f ? new JikanDateParts { Year = f.Year, Month = f.Month, Day = f.Day } : null,
                        To = airedTo is { } t ? new JikanDateParts { Year = t.Year, Month = t.Month, Day = t.Day } : null,
                    },
                }
                : null,
            Rating = NullIfWhiteSpace(rating),
            Score = score,
            ScoredBy = scoredBy,
            Popularity = popularity,
            Favorites = favorites,
            Synopsis = synopsis,
            Season = season,
            Year = year,
            Theme = new JikanTheme
            {
                Openings = openings,
                Endings = endings,
            },
            External = external,
            Genres = genres,
        };
    }

    /// <summary>
    /// Parses a MyAnimeList characters &amp; staff page (<c>https://myanimelist.net/anime/{id}/_/characters</c>).
    /// </summary>
    public static (IReadOnlyList<JikanAnimeCharacterEntry> Characters, IReadOnlyList<JikanAnimeStaffEntry> Staff) ParseCharactersAndStaffPage(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return ([], []);

        var staffHeader = StaffHeaderRegex().Match(html);
        var charactersHtml = staffHeader.Success ? html[..staffHeader.Index] : html;
        var staffHtml = staffHeader.Success ? html[(staffHeader.Index + staffHeader.Length)..] : string.Empty;

        var characters = ParseCharactersSection(charactersHtml);
        var staff = ParseStaffSection(staffHtml);
        return (characters, staff);
    }

    /// <summary>
    /// Parses a MyAnimeList character page (<c>https://myanimelist.net/character/{id}</c>).
    /// </summary>
    public static JikanCharacterFull ParseCharacterPage(int characterId, string html)
    {
        var name = string.Empty;
        string? nameKanji = null;
        var headerMatch = NormalHeaderRegex().Match(html);
        if (headerMatch.Success)
        {
            var inner = headerMatch.Groups[1].Value;
            var smallMatch = SmallTagRegex().Match(inner);
            if (smallMatch.Success)
            {
                var rawKanji = CleanText(smallMatch.Groups[1].Value).Trim('(', ')').Trim();
                nameKanji = NullIfWhiteSpace(rawKanji);
                inner = inner.Remove(smallMatch.Index, smallMatch.Length);
            }

            name = CleanText(inner);
        }

        string? imageUrl = null;
        var imgMatch = AnyCharacterImageUrlRegex().Match(html);
        if (imgMatch.Success)
            imageUrl = imgMatch.Value;

        var favorites = ParseFavorites(html);

        return new JikanCharacterFull
        {
            MalId = characterId,
            Url = $"https://myanimelist.net/character/{characterId}",
            Images = BuildImages(imageUrl),
            Name = NullIfWhiteSpace(name),
            NameKanji = nameKanji,
            Favorites = favorites,
        };
    }

    /// <summary>
    /// Parses a MyAnimeList person page (<c>https://myanimelist.net/people/{id}</c>).
    /// </summary>
    public static JikanPersonFull ParsePersonPage(int personId, string html)
    {
        var name = CleanText(TitleNameRegex().Match(html).Groups[1].Value);

        string? givenName = null;
        string? familyName = null;
        string? birthday = null;
        string? websiteUrl = null;

        foreach (Match m in InlineDarkTextFieldRegex().Matches(html))
        {
            var label = CleanText(m.Groups[1].Value).ToLowerInvariant();
            var value = CleanText(m.Groups[2].Value);
            if (string.IsNullOrWhiteSpace(value))
                continue;

            switch (label)
            {
                case "given name":
                    givenName ??= value;
                    break;
                case "family name":
                    familyName ??= value;
                    break;
                case "birthday":
                    birthday ??= value;
                    break;
            }
        }

        var websiteIdx = html.IndexOf(">Website:</span>", StringComparison.OrdinalIgnoreCase);
        if (websiteIdx >= 0)
        {
            var slice = html.Substring(websiteIdx, Math.Min(300, html.Length - websiteIdx));
            var anchor = AnchorHrefRegex().Match(slice);
            if (anchor.Success)
                websiteUrl = WebUtility.HtmlDecode(anchor.Groups[1].Value.Trim());
        }

        string? imageUrl = null;
        var imgMatch = AnyPersonImageUrlRegex().Match(html);
        if (imgMatch.Success)
            imageUrl = imgMatch.Value;

        var favorites = ParseFavorites(html);

        return new JikanPersonFull
        {
            MalId = personId,
            Url = $"https://myanimelist.net/people/{personId}",
            Images = BuildImages(imageUrl),
            WebsiteUrl = websiteUrl,
            Name = NullIfWhiteSpace(name),
            GivenName = givenName,
            FamilyName = familyName,
            Birthday = birthday,
            Favorites = favorites,
        };
    }

    private static List<JikanAnimeCharacterEntry> ParseCharactersSection(string html)
    {
        var results = new List<JikanAnimeCharacterEntry>();
        var matches = CharacterTableStartRegex().Matches(html);
        if (matches.Count == 0)
            return results;

        for (var i = 0; i < matches.Count; i++)
        {
            var start = matches[i].Index;
            var end = i + 1 < matches.Count ? matches[i + 1].Index : html.Length;
            var block = html[start..end];

            var idMatch = CharacterLinkIdRegex().Match(block);
            if (!idMatch.Success || !int.TryParse(idMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var charId))
                continue;

            var nameMatch = CharacterNameRegex().Match(block);
            var charName = CleanText(nameMatch.Groups[1].Value);

            var vaTableIndex = block.IndexOf("js-anime-character-va", StringComparison.OrdinalIgnoreCase);
            var charOnlyBlock = vaTableIndex >= 0 ? block[..vaTableIndex] : block;

            string? charImgUrl = null;
            var charImgMatch = ImgSrcAttrRegex().Match(charOnlyBlock);
            if (charImgMatch.Success)
                charImgUrl = WebUtility.HtmlDecode(charImgMatch.Groups[1].Value.Trim());

            string? role = null;
            var roleMatch = CharacterRoleRegex().Match(charOnlyBlock);
            if (roleMatch.Success)
            {
                role = roleMatch.Groups[1].Value.Trim();
            }
            else
            {
                var roleFallback = CharacterRoleFallbackRegex().Match(charOnlyBlock);
                if (roleFallback.Success)
                {
                    role = roleFallback.Groups[1].Value.Equals("m", StringComparison.OrdinalIgnoreCase)
                        ? "Main"
                        : "Supporting";
                }
            }

            int? favorites = null;
            var favMatch = CharacterFavoritesRegex().Match(charOnlyBlock);
            if (favMatch.Success && int.TryParse(favMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedFav))
                favorites = parsedFav;

            var voiceActors = new List<JikanVoiceActorEntry>();
            foreach (Match vaMatch in VoiceActorRowRegex().Matches(block))
            {
                var row = vaMatch.Groups[1].Value;
                var personMatch = PersonTextLinkRegex().Match(row);
                if (!personMatch.Success || !int.TryParse(personMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var personId))
                    continue;

                var personName = CleanText(personMatch.Groups[2].Value);
                var langMatch = VoiceActorLanguageRegex().Match(row);
                var language = CleanText(langMatch.Groups[1].Value);

                string? vaImgUrl = null;
                var vaImgMatch = ImgSrcAttrRegex().Match(row);
                if (vaImgMatch.Success)
                    vaImgUrl = WebUtility.HtmlDecode(vaImgMatch.Groups[1].Value.Trim());

                voiceActors.Add(new JikanVoiceActorEntry
                {
                    Person = new JikanPersonRef
                    {
                        MalId = personId,
                        Url = $"https://myanimelist.net/people/{personId}",
                        Images = BuildImages(vaImgUrl),
                        Name = personName,
                    },
                    Language = NullIfWhiteSpace(language),
                });
            }

            results.Add(new JikanAnimeCharacterEntry
            {
                Character = new JikanCharacterRef
                {
                    MalId = charId,
                    Url = $"https://myanimelist.net/character/{charId}",
                    Images = BuildImages(charImgUrl),
                    Name = charName,
                },
                Role = role,
                Favorites = favorites,
                VoiceActors = voiceActors,
            });
        }

        return results;
    }

    private static List<JikanAnimeStaffEntry> ParseStaffSection(string html)
    {
        var results = new List<JikanAnimeStaffEntry>();
        if (string.IsNullOrWhiteSpace(html))
            return results;

        var footerIdx = html.IndexOf("id=\"footer-block\"", StringComparison.OrdinalIgnoreCase);
        if (footerIdx < 0)
            footerIdx = html.IndexOf("class=\"footer", StringComparison.OrdinalIgnoreCase);

        var section = footerIdx >= 0 ? html[..footerIdx] : html;

        foreach (Match tableMatch in TableBlockRegex().Matches(section))
        {
            var table = tableMatch.Groups[1].Value;
            var personMatch = PersonTextLinkRegex().Match(table);
            if (!personMatch.Success || !int.TryParse(personMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var personId))
                continue;

            var personName = CleanText(personMatch.Groups[2].Value);

            string? imgUrl = null;
            var imgMatch = ImgSrcAttrRegex().Match(table);
            if (imgMatch.Success)
                imgUrl = WebUtility.HtmlDecode(imgMatch.Groups[1].Value.Trim());

            var positions = new List<string>();
            var smallMatch = SmallTagRegex().Match(table);
            if (smallMatch.Success)
            {
                var posText = CleanText(smallMatch.Groups[1].Value);
                foreach (var pos in posText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    positions.Add(pos);
            }

            results.Add(new JikanAnimeStaffEntry
            {
                Person = new JikanPersonRef
                {
                    MalId = personId,
                    Url = $"https://myanimelist.net/people/{personId}",
                    Images = BuildImages(imgUrl),
                    Name = personName,
                },
                Positions = positions,
            });
        }

        return results;
    }

    private static List<string> ParseThemeBlock(Match blockMatch)
    {
        var list = new List<string>();
        if (!blockMatch.Success)
            return list;

        var block = blockMatch.Groups[1].Value;
        foreach (Match cell in ThemeSongCellRegex().Matches(block))
        {
            var raw = cell.Groups[1].Value;
            raw = InputTagRegex().Replace(raw, string.Empty);
            var text = CleanText(raw);
            if (string.IsNullOrWhiteSpace(text))
                continue;

            if (_emptyThemeMarkers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                continue;

            list.Add(text);
        }

        return list;
    }

    private static Dictionary<string, string> ParseSidebarFields(string html)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in SidebarFieldRegex().Matches(html))
        {
            var key = CleanText(m.Groups[1].Value).TrimEnd(':');
            if (string.IsNullOrWhiteSpace(key) || dict.ContainsKey(key))
                continue;

            var value = CleanText(m.Groups[2].Value);
            if (!string.IsNullOrWhiteSpace(value))
                dict[key] = value;
        }

        return dict;
    }

    private static List<JikanExternalLink> ParseExternalLinks(string html)
    {
        var list = new List<JikanExternalLink>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match sec in ExternalLinksSectionRegex().Matches(html))
        {
            foreach (Match item in ExternalLinkItemRegex().Matches(sec.Groups[1].Value))
            {
                var url = WebUtility.HtmlDecode(item.Groups[1].Value.Trim());
                var name = CleanText(item.Groups[2].Value);
                if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(name))
                    continue;
                if (seen.Add(url))
                    list.Add(new JikanExternalLink { Name = name, Url = url });
            }
        }

        return list;
    }

    private static string? GetField(Dictionary<string, string> fields, string key)
        => fields.TryGetValue(key, out var val) ? val : null;

    private static int? ParseInt(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var m = IntegerRegex().Match(text);
        if (!m.Success)
            return null;

        var digits = m.Groups[1].Value.Replace(",", string.Empty);
        return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static int? ParseFavorites(string html)
    {
        var m = MemberFavoritesRegex().Match(html);
        if (!m.Success)
            return null;

        return int.TryParse(m.Groups[1].Value.Replace(",", string.Empty), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static JikanImages? BuildImages(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        return new JikanImages
        {
            Jpg = new JikanImageSet { ImageUrl = url },
        };
    }

    private static string CleanText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var noTags = AnyTagRegex().Replace(raw, string.Empty);
        var decoded = WebUtility.HtmlDecode(noTags).Replace('\u00A0', ' ');
        return WhitespaceRegex().Replace(decoded, " ").Trim();
    }

    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
