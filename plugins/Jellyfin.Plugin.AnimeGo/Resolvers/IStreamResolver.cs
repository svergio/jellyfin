using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.AnimeGo.Configuration;
using Jellyfin.Plugin.AnimeGo.Models;

namespace Jellyfin.Plugin.AnimeGo.Resolvers;

public interface IStreamResolver
{
    ProviderKind ProviderKind { get; }

    bool CanResolve(AnimeGoVideoOption option);

    Task<DirectStreamInfo?> ResolveAsync(AnimeGoVideoOption option, PluginConfiguration config, CancellationToken cancellationToken);
}
