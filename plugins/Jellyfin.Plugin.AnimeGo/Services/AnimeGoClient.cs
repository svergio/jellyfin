using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.AnimeGo.Configuration;
using Jellyfin.Plugin.AnimeGo.Models;

namespace Jellyfin.Plugin.AnimeGo.Services;

public class AnimeGoClient
{
    private static readonly Regex AnimeLinkRegex = new("href=\"(?<href>/anime/[^\"]+-(?<id>\\d+))\"", RegexOptions.Compiled);
    private static readonly Regex TitleRegex = new("<title>(?<title>.*?)</title>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex EpisodeRegex = new("data-episode=\"(?<id>\\d+)\"\\s+data-number=\"(?<num>\\d+)\"", RegexOptions.Compiled);
    private static readonly Regex VideoOptionRegex = new("data-player=\"(?<player>[^\"]+)\"[^>]*data-provider-title=\"(?<provider>[^\"]*)\"[^>]*data-translation-title=\"(?<translation>[^\"]*)\"", RegexOptions.Compiled);
    private readonly HttpClient _httpClient;

    public AnimeGoClient()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public async Task<List<AnimeGoCatalogItem>> GetCatalogAsync(PluginConfiguration config, CancellationToken cancellationToken)
    {
        var html = await GetStringAsync($"{config.BaseUrl.TrimEnd('/')}/anime", config, string.Empty, false, cancellationToken).ConfigureAwait(false);
        var map = new Dictionary<string, AnimeGoCatalogItem>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in AnimeLinkRegex.Matches(html))
        {
            var id = match.Groups["id"].Value;
            var href = match.Groups["href"].Value;
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(href))
            {
                continue;
            }

            var abs = BuildAbsolute(config.BaseUrl, href);
            if (map.ContainsKey(id))
            {
                continue;
            }

            var slug = href.Split('/').LastOrDefault() ?? id;
            var title = slug[..Math.Max(0, slug.LastIndexOf("-", StringComparison.Ordinal))].Replace('-', ' ').Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                title = slug;
            }

            map[id] = new AnimeGoCatalogItem
            {
                Id = id,
                Url = abs,
                    Title = title,
            };
        }

        return map.Values.Take(120).ToList();
    }

    public async Task<List<AnimeGoEpisode>> GetEpisodesAsync(PluginConfiguration config, string animeUrl, CancellationToken cancellationToken)
    {
        var html = await GetStringAsync(animeUrl, config, string.Empty, false, cancellationToken).ConfigureAwait(false);
        var title = ParseTitle(html);
        var episodes = new List<AnimeGoEpisode>();
        foreach (Match match in EpisodeRegex.Matches(html))
        {
            if (!int.TryParse(match.Groups["num"].Value, out var num))
            {
                continue;
            }

            episodes.Add(
                new AnimeGoEpisode
                {
                    EpisodeId = match.Groups["id"].Value,
                    Number = num,
                    Title = $"{title} - Episode {num}",
                });
        }

        return episodes
            .GroupBy(x => x.EpisodeId)
            .Select(g => g.First())
            .OrderBy(x => x.Number)
            .ToList();
    }

    public async Task<AnimeGoEpisodePayload> GetEpisodePayloadAsync(PluginConfiguration config, string animeUrl, string episodeId, CancellationToken cancellationToken)
    {
        var endpoint = $"{config.BaseUrl.TrimEnd('/')}/player/videos/{episodeId}";
        var json = await GetStringAsync(endpoint, config, animeUrl, true, cancellationToken).ConfigureAwait(false);

        using var doc = JsonDocument.Parse(json);
        var content = doc.RootElement.GetProperty("data").GetProperty("content").GetString() ?? string.Empty;
        var payload = new AnimeGoEpisodePayload
        {
            EpisodeId = episodeId
        };

        foreach (Match match in VideoOptionRegex.Matches(content))
        {
            var playerRaw = match.Groups["player"].Value.Replace("&amp;", "&", StringComparison.Ordinal);
            var player = playerRaw.StartsWith("//", StringComparison.Ordinal)
                ? "https:" + playerRaw
                : playerRaw;
            var provider = match.Groups["provider"].Value;

            payload.Options.Add(
                new AnimeGoVideoOption
                {
                    Translation = match.Groups["translation"].Value,
                    Provider = provider,
                    PlayerUrl = player,
                    ProviderKind = DetectProviderKind(player, provider),
                    Priority = GetPriority(provider),
                });
        }

        if (!string.IsNullOrWhiteSpace(config.PreferredDubbing))
        {
            payload.Options = payload.Options
                .OrderByDescending(o => o.Translation.Contains(config.PreferredDubbing, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return payload;
    }

    private async Task<string> GetStringAsync(string url, PluginConfiguration config, string referer, bool xhr, CancellationToken cancellationToken)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("User-Agent", config.UserAgent);
        req.Headers.Add("Accept-Language", "ru,en-US;q=0.9,en;q=0.8");
        if (!string.IsNullOrWhiteSpace(referer))
        {
            req.Headers.Referrer = new Uri(referer);
        }

        if (xhr)
        {
            req.Headers.Add("X-Requested-With", "XMLHttpRequest");
        }

        using var resp = await _httpClient.SendAsync(req, cancellationToken).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string ParseTitle(string html)
    {
        var match = TitleRegex.Match(html);
        if (!match.Success)
        {
            return "Anime";
        }

        var title = match.Groups["title"].Value.Trim();
        return string.IsNullOrWhiteSpace(title) ? "Anime" : title;
    }

    private static string BuildAbsolute(string baseUrl, string href)
    {
        if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return href;
        }

        return $"{baseUrl.TrimEnd('/')}/{href.TrimStart('/')}";
    }

    private static ProviderKind DetectProviderKind(string playerUrl, string providerTitle)
    {
        if (playerUrl.Contains("cdn-iframe", StringComparison.OrdinalIgnoreCase)
            || providerTitle.Contains("CVH", StringComparison.OrdinalIgnoreCase)
            || providerTitle.Contains("Dream Cast", StringComparison.OrdinalIgnoreCase))
        {
            return ProviderKind.Cvh;
        }

        if (playerUrl.Contains("aniboom.one", StringComparison.OrdinalIgnoreCase)
            || providerTitle.Contains("AniBoom", StringComparison.OrdinalIgnoreCase))
        {
            return ProviderKind.AniBoom;
        }

        if (playerUrl.Contains("kodik", StringComparison.OrdinalIgnoreCase)
            || providerTitle.Contains("Kodik", StringComparison.OrdinalIgnoreCase))
        {
            return ProviderKind.Kodik;
        }

        return ProviderKind.Unknown;
    }

    private static int GetPriority(string providerTitle)
    {
        if (providerTitle.Contains("CVH", StringComparison.OrdinalIgnoreCase)
            || providerTitle.Contains("Dream Cast", StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        if (providerTitle.Contains("AniBoom", StringComparison.OrdinalIgnoreCase))
        {
            return 90;
        }

        if (providerTitle.Contains("Kodik", StringComparison.OrdinalIgnoreCase))
        {
            return 80;
        }

        return 10;
    }
}
