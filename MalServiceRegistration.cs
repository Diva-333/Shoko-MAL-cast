using Microsoft.Extensions.DependencyInjection;
using Shoko.Abstractions.Plugin;
using Shoko.Plugin.Mal.Providers;
using Shoko.Plugin.Mal.Services;
using Shoko.Plugin.Mal.Storage;

namespace Shoko.Plugin.Mal;

/// <summary>
/// Registers plugin services and forces registration of the <c>mal</c> metadata source.
/// </summary>
public class MalServiceRegistration : IPluginServiceRegistration
{
    /// <inheritdoc />
    public static void RegisterServices(IServiceCollection serviceCollection, IApplicationPaths applicationPaths)
    {
        // Trigger the static constructor before metadata source registration closes.
        _ = MalSources.Mal;

        serviceCollection.AddSingleton<MalRateLimiter>();
        serviceCollection.AddSingleton<MalImageUrlStore>();
        serviceCollection.AddSingleton<MalThemeStore>();
        // Register the concrete provider type only (never under contract interfaces).
        serviceCollection.AddSingleton<MalMetadataProvider>();

        serviceCollection.AddHttpClient<MalWebClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
        });

        serviceCollection.AddHttpClient<JikanClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Shoko.Plugin.Mal/1.0");
        });
    }
}
