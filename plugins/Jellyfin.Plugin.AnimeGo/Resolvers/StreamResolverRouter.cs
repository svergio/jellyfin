using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.AnimeGo.Configuration;
using Jellyfin.Plugin.AnimeGo.Models;

namespace Jellyfin.Plugin.AnimeGo.Resolvers;

public class StreamResolverRouter
{
    private readonly IReadOnlyList<IStreamResolver> _resolvers;

    public StreamResolverRouter(IEnumerable<IStreamResolver> resolvers)
    {
        _resolvers = resolvers.ToList();
    }

    public async Task<DirectStreamInfo?> ResolveFirstAsync(
        IReadOnlyList<AnimeGoVideoOption> options,
        PluginConfiguration config,
        CancellationToken cancellationToken)
    {
        var ordered = OrderOptions(options, config);
        foreach (var option in ordered)
        {
            foreach (var resolver in _resolvers)
            {
                if (!resolver.CanResolve(option))
                {
                    continue;
                }

                try
                {
                    var attempts = Math.Max(1, config.RetryCount + 1);
                    for (var i = 0; i < attempts; i++)
                    {
                        var resolved = await resolver.ResolveAsync(option, config, cancellationToken).ConfigureAwait(false);
                        if (resolved is null || string.IsNullOrWhiteSpace(resolved.Url))
                        {
                            continue;
                        }

                        if (!LooksLikeManifest(resolved.Url))
                        {
                            continue;
                        }

                        return resolved;
                    }
                }
                catch
                {
                    // Continue with next candidate resolver.
                }
            }
        }

        return null;
    }

    private static IEnumerable<AnimeGoVideoOption> OrderOptions(IReadOnlyList<AnimeGoVideoOption> options, PluginConfiguration config)
    {
        var preferredProviders = ParseProviders(config.PreferredProviders);
        return options
            .OrderBy(
                x =>
                {
                    var idx = preferredProviders.IndexOf(x.ProviderKind);
                    return idx < 0 ? int.MaxValue : idx;
                })
            .ThenByDescending(
                x => !string.IsNullOrWhiteSpace(config.PreferredDubbing)
                    && x.Translation.Contains(config.PreferredDubbing, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x => x.Priority);
    }

    private static List<ProviderKind> ParseProviders(string raw)
    {
        var list = new List<ProviderKind>();
        foreach (var token in raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (Enum.TryParse<ProviderKind>(token, true, out var kind) && !list.Contains(kind))
            {
                list.Add(kind);
            }
        }

        if (list.Count == 0)
        {
            list.AddRange([ProviderKind.Cvh, ProviderKind.AniBoom, ProviderKind.Kodik]);
        }

        return list;
    }

    private static bool LooksLikeManifest(string url)
    {
        return url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase)
            || url.Contains(".mpd", StringComparison.OrdinalIgnoreCase)
            || url.Contains("video.m3u8", StringComparison.OrdinalIgnoreCase)
            || url.Contains("type=1", StringComparison.OrdinalIgnoreCase)
            || url.Contains("type=2", StringComparison.OrdinalIgnoreCase);
    }
}
