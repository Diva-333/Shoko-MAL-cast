using Microsoft.Extensions.DependencyInjection;
using Shoko.Abstractions.Metadata.Services;
using Shoko.Abstractions.Plugin;

namespace Shoko.Plugin.Mal;

/// <summary>
/// Entry point for the MyAnimeList metadata plugin.
/// </summary>
public class MalPlugin : IPlugin
{
    /// <summary>
    /// Stable plugin identifier; must match <c>PackageID</c> assembly metadata.
    /// </summary>
    public const string PluginIdString = "8f3c6b2a-4d1e-49a7-9c5b-2e8a1f6d3b04";

    /// <inheritdoc />
    public Guid ID { get; } = new(PluginIdString);

    /// <inheritdoc />
    public string Name => "MyAnimeList Metadata";

    /// <inheritdoc />
    public string Description => "Fetches MyAnimeList anime metadata, characters, voice actors, optional staff, portraits, and opening/ending themes via Jikan v4.";

    /// <inheritdoc />
    public void Setup(IServiceProvider serviceProvider)
    {
        var imageManager = serviceProvider.GetRequiredService<IImageManager>();
        imageManager.RegisterTemplateUrl(MalSources.Mal, MalSources.ImageTemplateUrl);
    }
}
