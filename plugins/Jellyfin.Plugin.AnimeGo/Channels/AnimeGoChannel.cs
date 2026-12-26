using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.AnimeGo.Configuration;
using Jellyfin.Plugin.AnimeGo.Models;
using Jellyfin.Plugin.AnimeGo.Resolvers;
using Jellyfin.Plugin.AnimeGo.Services;
using MediaBrowser.Controller.Channels;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Channels;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.MediaInfo;

namespace Jellyfin.Plugin.AnimeGo.Channels;

public class AnimeGoChannel : IChannel
{
    private readonly AnimeGoClient _client;
    private readonly AnimeGoCache _cache;
    private readonly StreamResolverRouter _resolverRouter;

    public AnimeGoChannel(AnimeGoClient client, AnimeGoCache cache, StreamResolverRouter resolverRouter)
    {
        _client = client;
        _cache = cache;
        _resolverRouter = resolverRouter;
    }

    public string Name => "AnimeGo";

    public string Description => "AnimeGo channel catalog and episode links.";

    public string DataVersion => "1";

    public string HomePageUrl => this.CurrentConfig.BaseUrl;

    public ChannelParentalRating ParentalRating => ChannelParentalRating.Adult;

    private PluginConfiguration CurrentConfig => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    public InternalChannelFeatures GetChannelFeatures()
    {
        return new InternalChannelFeatures
        {
            MediaTypes = [ChannelMediaType.Video],
            ContentTypes = [ChannelMediaContentType.Episode],
            SupportsSortOrderToggle = true,
            MaxPageSize = 200,
        };
    }

    public bool IsEnabledFor(string userId)
    {
        return true;
    }

    public async Task<ChannelItemResult> GetChannelItems(InternalChannelItemQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var folderId = query.FolderId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(folderId))
        {
            return await this.GetCatalogItems(query, cancellationToken).ConfigureAwait(false);
        }

        if (folderId.StartsWith("anime:", StringComparison.Ordinal))
        {
            return await this.GetEpisodeItems(query, folderId, cancellationToken).ConfigureAwait(false);
        }

        return new ChannelItemResult
        {
            Items = [],
        };
    }

    public Task<DynamicImageResponse> GetChannelImage(ImageType type, CancellationToken cancellationToken)
    {
        return Task.FromResult(
            new DynamicImageResponse
            {
                HasImage = false,
            });
    }

    public IEnumerable<ImageType> GetSupportedChannelImages()
    {
        return [];
    }

    private async Task<ChannelItemResult> GetCatalogItems(InternalChannelItemQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var cfg = this.CurrentConfig;
            if (!this._cache.TryGet("catalog", cfg.CacheTtlMinutes, out List<AnimeGoCatalogItem>? catalog))
            {
                catalog = await this._client.GetCatalogAsync(cfg, cancellationToken).ConfigureAwait(false);
                this._cache.Set("catalog", catalog);
            }

            catalog ??= [];
            var page = ApplyPaging(catalog, query);
            var items = page
                .Select(
                    anime => new ChannelItemInfo
                    {
                        Id = BuildAnimeFolderId(anime),
                        Name = anime.Title,
                        Type = ChannelItemType.Folder,
                        FolderType = ChannelFolderType.Container,
                        MediaType = ChannelMediaType.Video,
                        HomePageUrl = anime.Url,
                    })
                .ToArray();

            return new ChannelItemResult
            {
                Items = items,
                TotalRecordCount = catalog.Count,
            };
        }
        catch (Exception ex)
        {
            return ErrorResult($"Catalog error: {ex.Message}");
        }
    }

    private async Task<ChannelItemResult> GetEpisodeItems(InternalChannelItemQuery query, string folderId, CancellationToken cancellationToken)
    {
        if (!TryParseAnimeFolderId(folderId, out var animeId, out var animeUrl))
        {
            return new ChannelItemResult { Items = [] };
        }

        try
        {
            var cfg = this.CurrentConfig;
            var cacheKey = $"episodes_{animeId}";
            if (!this._cache.TryGet(cacheKey, cfg.CacheTtlMinutes, out List<AnimeGoEpisode>? episodes))
            {
                episodes = await this._client.GetEpisodesAsync(cfg, animeUrl, cancellationToken).ConfigureAwait(false);
                this._cache.Set(cacheKey, episodes);
            }

            episodes ??= [];
            var page = ApplyPaging(episodes, query);
            var items = new List<ChannelItemInfo>(page.Count);
            foreach (var episode in page)
            {
                var payloadKey = $"payload_{episode.EpisodeId}";
                if (!this._cache.TryGet(payloadKey, cfg.CacheTtlMinutes, out AnimeGoEpisodePayload? payload))
                {
                    payload = await this._client.GetEpisodePayloadAsync(cfg, animeUrl, episode.EpisodeId, cancellationToken).ConfigureAwait(false);
                    this._cache.Set(payloadKey, payload);
                }

                var stream = await ResolveDirectStreamAsync(payload, cfg, payloadKey, cancellationToken).ConfigureAwait(false);
                if (stream is null)
                {
                    if (cfg.StrictDirectStreamOnly)
                    {
                        items.Add(CreateUnavailableItem(animeId, episode.EpisodeId, episode.Number, "No direct stream found"));
                        continue;
                    }

                    var fallback = payload?.Options.FirstOrDefault();
                    if (fallback is null)
                    {
                        items.Add(CreateUnavailableItem(animeId, episode.EpisodeId, episode.Number, "No provider links"));
                        continue;
                    }

                    stream = new DirectStreamInfo
                    {
                        Url = fallback.PlayerUrl,
                        ManifestKind = ManifestKind.Unknown,
                        ProviderKind = fallback.ProviderKind,
                        ProviderTitle = fallback.Provider,
                        Translation = fallback.Translation,
                    };
                }

                items.Add(
                    new ChannelItemInfo
                    {
                        Id = $"episode:{animeId}:{episode.EpisodeId}",
                        Name = $"Episode {episode.Number} ({stream.Translation})",
                        Overview = $"Provider: {stream.ProviderTitle} ({stream.ProviderKind})",
                        Type = ChannelItemType.Media,
                        MediaType = ChannelMediaType.Video,
                        ContentType = ChannelMediaContentType.Episode,
                        HomePageUrl = animeUrl,
                        IsLiveStream = false,
                        RunTimeTicks = null,
                        MediaSources =
                        {
                            new MediaSourceInfo
                            {
                                Path = stream.Url,
                                Protocol = MediaProtocol.Http,
                                SupportsDirectPlay = true,
                                SupportsDirectStream = true,
                                IsRemote = true,
                            },
                        },
                    });
            }

            return new ChannelItemResult
            {
                Items = items,
                TotalRecordCount = episodes.Count,
            };
        }
        catch (Exception ex)
        {
            return ErrorResult($"Episode error: {ex.Message}");
        }
    }

    private static List<T> ApplyPaging<T>(List<T> source, InternalChannelItemQuery query)
    {
        var start = query.StartIndex.GetValueOrDefault(0);
        var limit = query.Limit.GetValueOrDefault(source.Count);
        if (start < 0)
        {
            start = 0;
        }

        if (limit < 1)
        {
            limit = source.Count;
        }

        return source.Skip(start).Take(limit).ToList();
    }

    private static string BuildAnimeFolderId(AnimeGoCatalogItem item)
    {
        return $"anime:{item.Id}:{Uri.EscapeDataString(item.Url)}";
    }

    private static bool TryParseAnimeFolderId(string folderId, out string animeId, out string animeUrl)
    {
        animeId = string.Empty;
        animeUrl = string.Empty;
        var parts = folderId.Split(':', 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || !parts[0].Equals("anime", StringComparison.Ordinal))
        {
            return false;
        }

        animeId = parts[1];
        animeUrl = Uri.UnescapeDataString(parts[2]);
        return !string.IsNullOrWhiteSpace(animeId) && !string.IsNullOrWhiteSpace(animeUrl);
    }

    private static ChannelItemResult ErrorResult(string message)
    {
        return new ChannelItemResult
        {
            Items =
            [
                new ChannelItemInfo
                {
                    Id = "error",
                    Name = message,
                    Overview = "Check plugin configuration and AnimeGo availability.",
                    Type = ChannelItemType.Folder,
                    FolderType = ChannelFolderType.Container,
                    MediaType = ChannelMediaType.Video,
                },
            ],
            TotalRecordCount = 1,
        };
    }

    private async Task<DirectStreamInfo?> ResolveDirectStreamAsync(
        AnimeGoEpisodePayload? payload,
        PluginConfiguration config,
        string payloadKey,
        CancellationToken cancellationToken)
    {
        if (payload is null || payload.Options.Count == 0)
        {
            return null;
        }

        var streamCacheKey = $"stream_{payloadKey}";
        if (_cache.TryGet(streamCacheKey, config.StreamCacheTtlMinutes, out DirectStreamInfo? cached))
        {
            return cached;
        }

        var stream = await _resolverRouter.ResolveFirstAsync(payload.Options, config, cancellationToken).ConfigureAwait(false);
        if (stream is not null)
        {
            _cache.Set(streamCacheKey, stream);
        }

        return stream;
    }

    private static ChannelItemInfo CreateUnavailableItem(string animeId, string episodeId, int episodeNumber, string reason)
    {
        return new ChannelItemInfo
        {
            Id = $"episode-unavailable:{animeId}:{episodeId}",
            Name = $"Episode {episodeNumber} unavailable",
            Overview = reason,
            Type = ChannelItemType.Folder,
            FolderType = ChannelFolderType.Container,
            MediaType = ChannelMediaType.Video,
        };
    }
}
