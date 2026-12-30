using Shoko.Abstractions.Metadata;

namespace Shoko.Plugin.Mal;

/// <summary>
/// Owns registration of the <c>mal</c> metadata source and shared constants.
/// </summary>
public static class MalSources
{
    /// <summary>
    /// Template URL for MyAnimeList CDN images. <c>{0}</c> is replaced with the
    /// relative path beneath <c>https://cdn.myanimelist.net/images/</c>.
    /// </summary>
    public const string ImageTemplateUrl = "https://cdn.myanimelist.net/images/{0}";

    static MalSources()
    {
        Mal = MetadataSource.Register(
            "MyAnimeList",
            "mal",
            aliases: ["myanimelist"],
            description: "MyAnimeList anime, character, voice actor, staff, and theme metadata."
        );
    }

    /// <summary>
    /// The registered MyAnimeList metadata source (<c>mal</c>).
    /// </summary>
    public static MetadataSource Mal { get; }
}
