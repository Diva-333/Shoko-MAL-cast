using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Shoko.Abstractions.Config;

namespace Shoko.Plugin.Mal;

/// <summary>
/// Configuration for the MyAnimeList metadata provider.
/// </summary>
public class MalConfiguration : IMetadataProviderConfiguration
{
    /// <summary>
    /// Maximum number of characters to store per anime. Main characters are
    /// always kept before supporting characters. Set to <c>0</c> for unlimited.
    /// </summary>
    [Display(
        Name = "Maximum Characters",
        Description = "Maximum number of characters (and their voice actors) to store per anime. Main characters are always kept before supporting characters. Set to 0 for no limit."
    )]
    [DefaultValue(150)]
    [Range(0, 2000)]
    public int MaxCharacters { get; set; } = 150;

    /// <summary>
    /// Whether to fetch staff/crew credits from MAL.
    /// </summary>
    [Display(
        Name = "Fetch Staff",
        Description = "Fetch staff and crew credits from MyAnimeList in addition to characters and voice actors."
    )]
    [DefaultValue(false)]
    public bool FetchStaff { get; set; } = false;

    /// <summary>
    /// Whether to store opening and ending theme strings from MAL.
    /// </summary>
    [Display(
        Name = "Fetch Openings & Endings",
        Description = "Store opening and ending theme strings from MyAnimeList."
    )]
    [DefaultValue(true)]
    public bool FetchThemes { get; set; } = true;

    /// <summary>
    /// Whether to convert MAL <c>"Last, First"</c> names to <c>"First Last"</c>.
    /// </summary>
    [Display(
        Name = "Normalize Comma Names",
        Description = "Convert MyAnimeList names formatted as \"Last, First\" into \"First Last\"."
    )]
    [DefaultValue(true)]
    public bool NormalizeCommaNames { get; set; } = true;

    /// <summary>
    /// Optional self-hosted Jikan v4 base URL. Leave empty to fetch directly from <c>myanimelist.net</c>.
    /// </summary>
    [Display(
        Name = "Custom Jikan API Base URL",
        Description = "Optional self-hosted Jikan v4 base URL (e.g. http://localhost:8080/v4/). Leave empty to fetch directly from myanimelist.net."
    )]
    [DefaultValue("")]
    public string JikanApiBaseUrl { get; set; } = "";

    /// <summary>
    /// Minimum delay in milliseconds between outgoing HTTP requests.
    /// </summary>
    [Display(
        Name = "Minimum Request Interval (ms)",
        Description = "Minimum delay in milliseconds between outgoing requests to respect rate limits."
    )]
    [DefaultValue(1200)]
    [Range(100, 10000)]
    public int MinRequestIntervalMs { get; set; } = 1200;
}
