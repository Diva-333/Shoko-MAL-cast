using Shoko.Abstractions.Connectivity.Suspensions;
using Shoko.Plugin.Mal.Providers;

namespace Shoko.Plugin.Mal;

/// <summary>
/// Tracks Jikan API suspension status and holds back <see cref="MalMetadataProvider"/> jobs.
/// </summary>
public sealed class MalSuspensionProvider : ISuspensionProvider
{
    /// <inheritdoc />
    public string Name => "MyAnimeList (Jikan)";

    /// <inheritdoc />
    public string? Description => "Suspends MyAnimeList metadata jobs when Jikan rate limits or returns server errors.";

    /// <inheritdoc />
    public IReadOnlyList<Type> HeldProviderTypes { get; } = [typeof(MalMetadataProvider)];

    /// <inheritdoc />
    public Task Lift(SuspensionKind kind, CancellationToken token) => Task.CompletedTask;
}
