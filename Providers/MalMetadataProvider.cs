using Microsoft.Extensions.Logging;
using Shoko.Abstractions.Config;
using Shoko.Abstractions.Metadata;
using Shoko.Abstractions.Metadata.Anidb;
using Shoko.Abstractions.Metadata.CrossReferences;
using Shoko.Abstractions.Metadata.Enums;
using Shoko.Abstractions.Metadata.Image;
using Shoko.Abstractions.Metadata.Matching;
using Shoko.Abstractions.Metadata.Providers;
using Shoko.Abstractions.Metadata.Search;
using Shoko.Abstractions.Metadata.Services;
using Shoko.Abstractions.Metadata.Storage;
using Shoko.Abstractions.Metadata.Stub;
using Shoko.Plugin.Mal.Services;
using Shoko.Plugin.Mal.Storage;

namespace Shoko.Plugin.Mal.Providers;

/// <summary>
/// MyAnimeList metadata provider fetching directly from <c>myanimelist.net</c> by default,
/// with optional support for a self-hosted Jikan v4 server.
/// Fetches anime details, characters, voice actors, optional staff, portraits, and OP/ED themes.
/// </summary>
public class MalMetadataProvider(
    MalWebClient malWebClient,
    JikanClient jikanClient,
    IMetadataSeriesStore seriesStore,
    IMetadataPeopleStore peopleStore,
    IMetadataService metadataService,
    IMetadataLinkingService linkingService,
    MalImageUrlStore imageUrlStore,
    MalThemeStore themeStore,
    ConfigurationProvider<MalConfiguration> configurationProvider,
    ILogger<MalMetadataProvider> logger
) : IMetadataSeriesProvider,
    IMetadataSeriesLinkingProvider,
    IMetadataAutoLinkingProvider,
    IMetadataEntityProvider,
    IMetadataImageProvider,
    IMetadataProvider<MalConfiguration>
{
    private static readonly HashSet<MetadataEntityType> _defaultEnabledKinds = [MetadataEntityType.Series];
    private static readonly HashSet<MetadataEntityType> _linkableEntityTypes = [MetadataEntityType.Series];

    private bool UseCustomJikan => !string.IsNullOrWhiteSpace(configurationProvider.Load().JikanApiBaseUrl);

    /// <inheritdoc />
    public string Name => "MyAnimeList";

    /// <inheritdoc />
    public MetadataSource Source => MalSources.Mal;

    /// <inheritdoc />
    public string? Description => "Fetches MyAnimeList anime metadata, characters, voice actors, optional staff, portraits, and themes directly from myanimelist.net (or an optional custom Jikan v4 URL).";

    /// <inheritdoc />
    public bool AutoLinkByDefault => true;

    /// <inheritdoc />
    public bool AutoLinkRestrictedByDefault => false;

    /// <inheritdoc />
    public IReadOnlySet<MetadataEntityType>? DefaultEnabledKinds => _defaultEnabledKinds;

    /// <inheritdoc />
    public int? MaxConcurrentJobs => 1;

    /// <inheritdoc />
    public IReadOnlySet<MetadataEntityType> LinkableEntityTypes => _linkableEntityTypes;

    /// <inheritdoc />
    public MetadataEntityScope EntityScope { get; } = MetadataEntityScope.ForSource(
        MalSources.Mal,
        MetadataEntityType.Character,
        MetadataEntityType.Creator
    );

    /// <inheritdoc />
    public async Task RefreshSeries(MetadataGuid seriesID, MetadataRefreshOptions options, CancellationToken cancellationToken = default)
    {
        if (!seriesID.TryGetNumericID<int>(out var malId) || malId <= 0)
        {
            logger.LogWarning("Cannot refresh MAL series with non-numeric ID {SeriesID}.", seriesID);
            return;
        }

        var config = configurationProvider.Load();
        var useJikan = !string.IsNullOrWhiteSpace(config.JikanApiBaseUrl);
        var anime = useJikan
            ? await jikanClient.GetAnimeFullAsync(malId, cancellationToken).ConfigureAwait(false)
            : await malWebClient.GetAnimeFullAsync(malId, cancellationToken).ConfigureAwait(false);
        if (anime is null)
        {
            logger.LogWarning("MAL anime {MalId} was not found.", malId);
            return;
        }

        var imageEntries = new List<(MetadataGuid Id, string? ResourceId)>();
        var posterResourceId = MalMappingHelpers.PickImageResourceId(anime.Images);
        if (posterResourceId is not null)
            imageEntries.Add((seriesID, posterResourceId));

        var defaultImages = posterResourceId is not null
            ? new Dictionary<ImageEntityType, string> { [ImageEntityType.Primary] = posterResourceId }
            : null;

        var overviews = string.IsNullOrWhiteSpace(anime.Synopsis)
            ? Array.Empty<IText>()
            :
            [
                new TextStub
                {
                    Source = MalSources.Mal,
                    Language = TitleLanguage.English,
                    LanguageCode = "en",
                    Value = anime.Synopsis.Trim(),
                },
            ];

        var resources = new List<Resource>
        {
            new()
            {
                Type = ResourceType.CrossReference,
                Name = "MyAnimeList",
                Url = anime.Url ?? $"https://myanimelist.net/anime/{malId}",
                ID = malId.ToString(),
            },
        };

        foreach (var ext in anime.External)
        {
            if (string.IsNullOrWhiteSpace(ext.Name) || string.IsNullOrWhiteSpace(ext.Url))
                continue;

            resources.Add(new Resource
            {
                Type = ResourceType.Website,
                Name = ext.Name.Trim(),
                Url = ext.Url.Trim(),
            });
        }

        var seriesData = new MetadataSeriesData
        {
            ID = seriesID,
            Titles = MalMappingHelpers.BuildSeriesTitles(anime),
            Overviews = overviews,
            Type = MalMappingHelpers.MapAnimeType(anime.Type),
            AirDate = MalMappingHelpers.TryParsePartialDate(anime.Aired?.Prop?.From, anime.Aired?.From),
            EndDate = MalMappingHelpers.TryParsePartialDate(anime.Aired?.Prop?.To, anime.Aired?.To),
            Rating = anime.Score ?? 0,
            RatingVotes = anime.ScoredBy ?? 0,
            Restricted = anime.Rating?.StartsWith("Rx", StringComparison.OrdinalIgnoreCase) == true,
            ReleaseStatus = MalMappingHelpers.MapReleaseStatus(anime.Status),
            SourceMaterial = MalMappingHelpers.MapSourceMaterial(anime.Source),
            OriginalLanguageCode = "ja",
            OriginalCountryCode = "JP",
            Popularity = anime.Popularity,
            FavoriteCount = anime.Favorites,
            Resources = resources,
            DefaultImageResourceIDs = defaultImages,
        };

        seriesStore.SaveSeries(seriesData);

        if (config.FetchThemes && anime.Theme is not null)
        {
            var openings = MalMappingHelpers.CleanThemes(anime.Theme.Openings);
            var endings = MalMappingHelpers.CleanThemes(anime.Theme.Endings);
            themeStore.Save(malId, openings, endings);
        }

        IReadOnlyList<JikanAnimeCharacterEntry> characterEntries;
        IReadOnlyList<JikanAnimeStaffEntry>? staffEntries = null;
        if (useJikan)
        {
            characterEntries = await jikanClient.GetAnimeCharactersAsync(malId, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var (parsedChars, parsedStaff) = await malWebClient.GetCharactersAndStaffAsync(malId, cancellationToken).ConfigureAwait(false);
            characterEntries = parsedChars;
            staffEntries = parsedStaff;
        }

        var selectedCharacters = MalMappingHelpers.SelectCharacters(characterEntries, config.MaxCharacters);

        var castList = new List<MetadataCastData>();
        foreach (var entry in selectedCharacters)
        {
            var character = entry.Character!;
            var characterGuid = new MetadataGuid(MalSources.Mal, MetadataEntityType.Character, character.MalId.ToString());
            var characterName = MalMappingHelpers.NormalizeName(character.Name, config.NormalizeCommaNames);
            if (string.IsNullOrWhiteSpace(characterName))
                characterName = $"Character {character.MalId}";

            var roleType = MalMappingHelpers.MapCastRoleType(entry.Role);
            var charImage = MalMappingHelpers.PickImageResourceId(character.Images);
            if (charImage is not null)
                imageEntries.Add((characterGuid, charImage));

            var voiceActors = entry.VoiceActors
                .Where(va => va.Person is { MalId: > 0 })
                .ToList();

            if (voiceActors.Count == 0)
            {
                castList.Add(new MetadataCastData
                {
                    CharacterID = characterGuid,
                    CharacterName = characterName,
                    CreatorID = null,
                    CreatorName = null,
                    Name = characterName,
                    RoleType = roleType,
                });
                continue;
            }

            foreach (var va in voiceActors)
            {
                var person = va.Person!;
                var creatorGuid = new MetadataGuid(MalSources.Mal, MetadataEntityType.Creator, person.MalId.ToString());
                var creatorName = MalMappingHelpers.NormalizeName(person.Name, config.NormalizeCommaNames);
                if (string.IsNullOrWhiteSpace(creatorName))
                    creatorName = $"Creator {person.MalId}";

                var vaImage = MalMappingHelpers.PickImageResourceId(person.Images);
                if (vaImage is not null)
                    imageEntries.Add((creatorGuid, vaImage));

                castList.Add(new MetadataCastData
                {
                    CharacterID = characterGuid,
                    CharacterName = characterName,
                    CreatorID = creatorGuid,
                    CreatorName = creatorName,
                    Name = characterName,
                    RoleType = roleType,
                    LanguageCode = MalMappingHelpers.MapLanguageCode(va.Language),
                });
            }
        }

        imageUrlStore.SetRange(imageEntries);
        peopleStore.SetCast(seriesID, castList);

        if (config.FetchStaff)
        {
            staffEntries ??= await jikanClient.GetAnimeStaffAsync(malId, cancellationToken).ConfigureAwait(false);
            var staffImages = new List<(MetadataGuid Id, string? ResourceId)>();
            var crewList = new List<MetadataCrewData>();

            foreach (var staff in staffEntries)
            {
                if (staff.Person is not { MalId: > 0 } person)
                    continue;

                var creatorGuid = new MetadataGuid(MalSources.Mal, MetadataEntityType.Creator, person.MalId.ToString());
                var creatorName = MalMappingHelpers.NormalizeName(person.Name, config.NormalizeCommaNames);
                if (string.IsNullOrWhiteSpace(creatorName))
                    creatorName = $"Creator {person.MalId}";

                var personImage = MalMappingHelpers.PickImageResourceId(person.Images);
                if (personImage is not null)
                    staffImages.Add((creatorGuid, personImage));

                foreach (var position in staff.Positions)
                {
                    if (string.IsNullOrWhiteSpace(position))
                        continue;

                    var trimmedPosition = position.Trim();
                    crewList.Add(new MetadataCrewData
                    {
                        CreatorID = creatorGuid,
                        CreatorName = creatorName,
                        Name = trimmedPosition,
                        RoleType = MalMappingHelpers.MapCrewRoleType(trimmedPosition),
                    });
                }
            }

            imageUrlStore.SetRange(staffImages);
            peopleStore.SetCrew(seriesID, crewList);
        }

        logger.LogInformation(
            "Refreshed MAL anime {MalId} with {CharacterCount} characters ({CastCount} cast credits).",
            malId,
            selectedCharacters.Count,
            castList.Count
        );
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<MetadataAutoLinkCandidate>> FindAutoLinks(int anidbAnimeID, CancellationToken cancellationToken = default)
    {
        var anidbGuid = new MetadataGuid(MetadataSource.AniDB, MetadataEntityType.Series, anidbAnimeID.ToString());
        var anidbAnime = metadataService.GetEntry<IAnidbAnime>(anidbGuid);
        if (anidbAnime is null)
            return Task.FromResult<IReadOnlyList<MetadataAutoLinkCandidate>>([]);

        var malIds = new List<int>();
        var seen = new HashSet<int>();

        foreach (var id in anidbAnime.MalIDs)
        {
            if (id > 0 && seen.Add(id))
                malIds.Add(id);
        }

        foreach (var hint in linkingService.GetCrossSourceHints(MalSources.Mal, anidbAnimeID))
        {
            if (hint.ID.EntityType == MetadataEntityType.Series &&
                hint.ID.TryGetNumericID<int>(out var hintMalId) &&
                hintMalId > 0 &&
                seen.Add(hintMalId))
            {
                malIds.Add(hintMalId);
            }
        }

        if (malIds.Count == 0)
            return Task.FromResult<IReadOnlyList<MetadataAutoLinkCandidate>>([]);

        var title = anidbAnime.PreferredTitle?.Value ?? $"AniDB Anime {anidbAnimeID}";
        var candidates = malIds
            .Select(malId => new MetadataAutoLinkCandidate
            {
                Result = new MetadataSeriesSearchResult
                {
                    ID = new MetadataGuid(MalSources.Mal, MetadataEntityType.Series, malId.ToString()),
                    Title = title,
                },
                AnidbAnimeID = anidbAnimeID,
                MatchRating = MatchRating.DateAndTitleMatches,
                Origin = MetadataAutoLinkOrigin.Search,
                IsLocal = true,
                IsRemote = false,
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<MetadataAutoLinkCandidate>>(candidates);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<MetadataSeriesSearchResult> Page, int TotalCount)> SearchSeries(
        MetadataSearchOptions options,
        CancellationToken cancellationToken = default
    )
    {
        var (items, total) = UseCustomJikan
            ? await jikanClient.SearchAnimeAsync(options.Query, options.Page, options.PageSize, !options.IncludeRestricted, cancellationToken).ConfigureAwait(false)
            : await malWebClient.SearchAnimeAsync(options.Query, options.PageSize, cancellationToken).ConfigureAwait(false);

        return (items.Select(ToSearchResult).ToList(), total);
    }

    /// <inheritdoc />
    public async Task<MetadataSeriesSearchResult?> LookupSeries(MetadataGuid seriesID, CancellationToken cancellationToken = default)
    {
        if (!seriesID.TryGetNumericID<int>(out var malId) || malId <= 0)
            return null;

        var anime = UseCustomJikan
            ? await jikanClient.GetAnimeFullAsync(malId, cancellationToken).ConfigureAwait(false)
            : await malWebClient.GetAnimeFullAsync(malId, cancellationToken).ConfigureAwait(false);
        return anime is null ? null : ToSearchResult(anime);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<EpisodeMatch>> MatchEpisodes(
        IAnidbAnime anime,
        IReadOnlyList<IAnidbEpisode> anidbEpisodes,
        MetadataGuid providerSeriesID,
        MetadataGuid? providerSeasonID = null,
        IReadOnlyList<IMetadataEpisodeCrossReference>? existing = null,
        bool? considerOtherLinks = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<EpisodeMatch>>([]);

    /// <inheritdoc />
    public async Task<bool> RefreshEntity(MetadataGuid entityID, CancellationToken cancellationToken = default)
    {
        if (!entityID.TryGetNumericID<int>(out var malId) || malId <= 0)
            return false;

        var config = configurationProvider.Load();
        var useJikan = !string.IsNullOrWhiteSpace(config.JikanApiBaseUrl);

        if (entityID.EntityType == MetadataEntityType.Character)
        {
            var character = useJikan
                ? await jikanClient.GetCharacterAsync(malId, cancellationToken).ConfigureAwait(false)
                : await malWebClient.GetCharacterAsync(malId, cancellationToken).ConfigureAwait(false);
            if (character is null)
                return false;

            var imageResourceId = MalMappingHelpers.PickImageResourceId(character.Images);
            imageUrlStore.Set(entityID, imageResourceId);

            var overviews = string.IsNullOrWhiteSpace(character.About)
                ? Array.Empty<IText>()
                :
                [
                    new TextStub
                    {
                        Source = MalSources.Mal,
                        Language = TitleLanguage.English,
                        LanguageCode = "en",
                        Value = character.About.Trim(),
                    },
                ];

            peopleStore.SaveCharacters(
            [
                new MetadataCharacterData
                {
                    ID = entityID,
                    Titles = MalMappingHelpers.BuildPersonTitles(character.Name, character.NameKanji, character.Nicknames, config.NormalizeCommaNames),
                    OriginalLanguageCode = "ja",
                    Overviews = overviews,
                    Resources =
                    [
                        new Resource
                        {
                            Type = ResourceType.CrossReference,
                            Name = "MyAnimeList",
                            Url = character.Url ?? $"https://myanimelist.net/character/{malId}",
                            ID = malId.ToString(),
                        },
                    ],
                    DefaultImageResourceIDs = imageResourceId is not null
                        ? new Dictionary<ImageEntityType, string> { [ImageEntityType.Primary] = imageResourceId }
                        : null,
                },
            ]);
            return true;
        }

        if (entityID.EntityType == MetadataEntityType.Creator)
        {
            var person = useJikan
                ? await jikanClient.GetPersonAsync(malId, cancellationToken).ConfigureAwait(false)
                : await malWebClient.GetPersonAsync(malId, cancellationToken).ConfigureAwait(false);
            if (person is null)
                return false;

            var imageResourceId = MalMappingHelpers.PickImageResourceId(person.Images);
            imageUrlStore.Set(entityID, imageResourceId);

            var nativeName = string.Concat(person.FamilyName?.Trim() ?? string.Empty, person.GivenName?.Trim() ?? string.Empty);
            if (string.IsNullOrWhiteSpace(nativeName))
                nativeName = null;

            var overviews = string.IsNullOrWhiteSpace(person.About)
                ? Array.Empty<IText>()
                :
                [
                    new TextStub
                    {
                        Source = MalSources.Mal,
                        Language = TitleLanguage.English,
                        LanguageCode = "en",
                        Value = person.About.Trim(),
                    },
                ];

            var resources = new List<Resource>
            {
                new()
                {
                    Type = ResourceType.CrossReference,
                    Name = "MyAnimeList",
                    Url = person.Url ?? $"https://myanimelist.net/people/{malId}",
                    ID = malId.ToString(),
                },
            };

            if (!string.IsNullOrWhiteSpace(person.WebsiteUrl))
            {
                resources.Add(new Resource
                {
                    Type = ResourceType.Website,
                    Name = "Website",
                    Url = person.WebsiteUrl.Trim(),
                });
            }

            peopleStore.SaveCreators(
            [
                new MetadataCreatorData
                {
                    ID = entityID,
                    Titles = MalMappingHelpers.BuildPersonTitles(person.Name, nativeName, person.AlternateNames, config.NormalizeCommaNames),
                    OriginalLanguageCode = "ja",
                    Overviews = overviews,
                    Type = CreatorType.Person,
                    BirthDay = MalMappingHelpers.TryParseFuzzyDate(person.Birthday),
                    Resources = resources,
                    DefaultImageResourceIDs = imageResourceId is not null
                        ? new Dictionary<ImageEntityType, string> { [ImageEntityType.Primary] = imageResourceId }
                        : null,
                },
            ]);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImageCandidate>?> GetImages(MetadataGuid entityID, CancellationToken cancellationToken = default)
    {
        if (imageUrlStore.TryGet(entityID, out var cached) && !string.IsNullOrWhiteSpace(cached))
            return [new ImageCandidate { ResourceID = cached, ImageType = ImageEntityType.Primary }];

        if (!entityID.TryGetNumericID<int>(out var malId) || malId <= 0)
            return [];

        string? fetched = null;
        var useJikan = UseCustomJikan;
        if (entityID.EntityType == MetadataEntityType.Series)
        {
            var anime = useJikan
                ? await jikanClient.GetAnimeFullAsync(malId, cancellationToken).ConfigureAwait(false)
                : await malWebClient.GetAnimeFullAsync(malId, cancellationToken).ConfigureAwait(false);
            fetched = MalMappingHelpers.PickImageResourceId(anime?.Images);
        }
        else if (entityID.EntityType == MetadataEntityType.Character)
        {
            var character = useJikan
                ? await jikanClient.GetCharacterAsync(malId, cancellationToken).ConfigureAwait(false)
                : await malWebClient.GetCharacterAsync(malId, cancellationToken).ConfigureAwait(false);
            fetched = MalMappingHelpers.PickImageResourceId(character?.Images);
        }
        else if (entityID.EntityType == MetadataEntityType.Creator)
        {
            var person = useJikan
                ? await jikanClient.GetPersonAsync(malId, cancellationToken).ConfigureAwait(false)
                : await malWebClient.GetPersonAsync(malId, cancellationToken).ConfigureAwait(false);
            fetched = MalMappingHelpers.PickImageResourceId(person?.Images);
        }

        if (string.IsNullOrWhiteSpace(fetched))
            return [];

        imageUrlStore.Set(entityID, fetched);
        return [new ImageCandidate { ResourceID = fetched, ImageType = ImageEntityType.Primary }];
    }

    /// <inheritdoc />
    public string? GetSiteUrl(IMetadata entry)
    {
        if (entry.ID.Source != MalSources.Mal)
            return null;

        if (entry.ID.EntityType == MetadataEntityType.Series)
            return $"https://myanimelist.net/anime/{entry.ID.ID}";
        if (entry.ID.EntityType == MetadataEntityType.Character)
            return $"https://myanimelist.net/character/{entry.ID.ID}";
        if (entry.ID.EntityType == MetadataEntityType.Creator)
            return $"https://myanimelist.net/people/{entry.ID.ID}";

        return null;
    }

    /// <inheritdoc />
    public Task CleanUp(MetadataGuid entryID, CancellationToken cancellationToken = default)
    {
        imageUrlStore.Remove(entryID);
        if (entryID.EntityType == MetadataEntityType.Series && entryID.TryGetNumericID<int>(out var malId))
            themeStore.Remove(malId);

        return Task.CompletedTask;
    }

    private static MetadataSeriesSearchResult ToSearchResult(JikanAnimeFull anime)
    {
        var posterResourceId = MalMappingHelpers.PickImageResourceId(anime.Images);
        var alternateTitles = anime.Titles
            .Select(t => t.Title)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        YearlySeason? season = anime.Season?.Trim().ToLowerInvariant() switch
        {
            "winter" => YearlySeason.Winter,
            "spring" => YearlySeason.Spring,
            "summer" => YearlySeason.Summer,
            "fall" => YearlySeason.Fall,
            _ => null,
        };

        return new MetadataSeriesSearchResult
        {
            ID = new MetadataGuid(MalSources.Mal, MetadataEntityType.Series, anime.MalId.ToString()),
            Title = anime.Title ?? anime.TitleEnglish ?? $"MAL Anime {anime.MalId}",
            OriginalTitle = anime.TitleJapanese,
            AlternateTitles = alternateTitles,
            OriginalLanguageCode = "ja",
            Overview = anime.Synopsis,
            IsRestricted = anime.Rating?.StartsWith("Rx", StringComparison.OrdinalIgnoreCase) == true,
            UserRating = anime.Score.HasValue ? (decimal)anime.Score.Value : null,
            UserVotes = anime.ScoredBy,
            PosterUrl = posterResourceId is not null ? string.Format(MalSources.ImageTemplateUrl, posterResourceId) : null,
            Genres = anime.Genres.Where(g => !string.IsNullOrWhiteSpace(g.Name)).Select(g => g.Name!.Trim()).ToList(),
            FirstAiredAt = MalMappingHelpers.TryParsePartialDate(anime.Aired?.Prop?.From, anime.Aired?.From),
            Type = MalMappingHelpers.MapAnimeType(anime.Type),
            Season = season,
            SeasonYear = anime.Year,
            EpisodeCount = anime.Episodes,
        };
    }
}
