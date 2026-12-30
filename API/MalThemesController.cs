using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shoko.Abstractions.Metadata;
using Shoko.Abstractions.Metadata.Services;
using Shoko.Plugin.Mal.Storage;

namespace Shoko.Plugin.Mal.API;

/// <summary>
/// Exposes stored MyAnimeList opening and ending theme strings.
/// </summary>
[ApiController]
[Authorize]
[Route("api/plugin/mal")]
public class MalThemesController(IMetadataService metadataService, MalThemeStore themeStore) : ControllerBase
{
    /// <summary>
    /// Gets stored opening and ending theme strings for a MAL anime ID.
    /// </summary>
    [HttpGet("anime/{malId:int}/themes")]
    public ActionResult<MalAnimeThemes> GetThemesByMalId([FromRoute] int malId)
    {
        var themes = themeStore.Get(malId);
        return themes is null ? NotFound() : Ok(themes);
    }

    /// <summary>
    /// Gets stored opening and ending theme strings for all MAL entries linked to a Shoko series.
    /// </summary>
    [HttpGet("series/{seriesId:int}/themes")]
    public ActionResult<IReadOnlyList<MalAnimeThemes>> GetThemesBySeriesId([FromRoute] int seriesId)
    {
        var series = metadataService.GetShokoSeriesByID(seriesId);
        if (series is null)
            return NotFound();

        var malIds = new List<int>();
        var seen = new HashSet<int>();

        foreach (var linked in series.GetLinkedSeries(MalSources.Mal))
        {
            if (linked.ID.TryGetNumericID<int>(out var malId) && malId > 0 && seen.Add(malId))
                malIds.Add(malId);
        }

        if (malIds.Count == 0)
        {
            foreach (var malId in series.AnidbAnime.MalIDs)
            {
                if (malId > 0 && seen.Add(malId))
                    malIds.Add(malId);
            }
        }

        var results = malIds
            .Select(themeStore.Get)
            .Where(t => t is not null)
            .Cast<MalAnimeThemes>()
            .ToList();

        return Ok(results);
    }
}
