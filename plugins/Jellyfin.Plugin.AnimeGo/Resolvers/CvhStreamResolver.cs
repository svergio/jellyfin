using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.AnimeGo.Configuration;
using Jellyfin.Plugin.AnimeGo.Models;

namespace Jellyfin.Plugin.AnimeGo.Resolvers;

public class CvhStreamResolver : IStreamResolver
{
    private static readonly Regex AttrRegex = new(
        "(?<attr>data-title-id|data-publisher-id|data-aggregator|season|episode|priority-voice)=\"(?<val>[^\"]*)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly HttpClient _httpClient;

    public CvhStreamResolver()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
    }

    public ProviderKind ProviderKind => ProviderKind.Cvh;

    public bool CanResolve(AnimeGoVideoOption option)
    {
        return option.ProviderKind == ProviderKind.Cvh
            || option.PlayerUrl.Contains("cdn-iframe", StringComparison.OrdinalIgnoreCase)
            || option.Provider.Contains("CVH", StringComparison.OrdinalIgnoreCase)
            || option.Provider.Contains("Dream Cast", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<DirectStreamInfo?> ResolveAsync(AnimeGoVideoOption option, PluginConfiguration config, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, config.ResolverTimeoutSec)));

        var iframeUrl = EnsureAbsolute(option.PlayerUrl, config.BaseUrl);
        var iframeHtml = await GetTextAsync(iframeUrl, config.UserAgent, config.BaseUrl, cts.Token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(iframeHtml))
        {
            return null;
        }

        var titleId = ReadAttr(iframeHtml, "data-title-id");
        var publisherId = ReadAttr(iframeHtml, "data-publisher-id");
        var aggregator = ReadAttr(iframeHtml, "data-aggregator");
        var season = ReadAttr(iframeHtml, "season");
        var episode = ReadAttr(iframeHtml, "episode");
        var voice = ReadAttr(iframeHtml, "priority-voice");
        if (string.IsNullOrWhiteSpace(titleId) || string.IsNullOrWhiteSpace(publisherId))
        {
            return null;
        }

        var playlistApi =
            $"https://plapi.cdnvideohub.com/api/v1/player/sv/playlist?pub={Uri.EscapeDataString(publisherId)}&id={Uri.EscapeDataString(titleId)}&aggr={Uri.EscapeDataString(aggregator)}";
        var playlistJson = await GetTextAsync(playlistApi, config.UserAgent, iframeUrl, cts.Token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(playlistJson))
        {
            return null;
        }

        string? vkId = null;
        using (var doc = JsonDocument.Parse(playlistJson))
        {
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var candidates = items.EnumerateArray()
                .Where(x => x.TryGetProperty("vkId", out _))
                .ToList();

            if (!string.IsNullOrWhiteSpace(season))
            {
                candidates = candidates
                    .Where(x => x.TryGetProperty("season", out var s) && s.ToString() == season)
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(episode))
            {
                candidates = candidates
                    .Where(x => x.TryGetProperty("episode", out var e) && e.ToString() == episode)
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(voice))
            {
                var voiceMatch = candidates
                    .FirstOrDefault(
                        x => x.TryGetProperty("voiceStudio", out var v)
                             && v.ToString().Contains(voice, StringComparison.OrdinalIgnoreCase));
                if (voiceMatch.ValueKind != JsonValueKind.Undefined
                    && voiceMatch.TryGetProperty("vkId", out var vk))
                {
                    vkId = vk.ToString();
                }
            }

            vkId ??= candidates.FirstOrDefault().TryGetProperty("vkId", out var firstVk)
                ? firstVk.ToString()
                : null;
        }

        if (string.IsNullOrWhiteSpace(vkId))
        {
            return null;
        }

        var videoApi = $"https://plapi.cdnvideohub.com/api/v1/player/sv/video/{Uri.EscapeDataString(vkId)}";
        var videoJson = await GetTextAsync(videoApi, config.UserAgent, iframeUrl, cts.Token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(videoJson))
        {
            return null;
        }

        using var videoDoc = JsonDocument.Parse(videoJson);
        if (!videoDoc.RootElement.TryGetProperty("sources", out var sources))
        {
            return null;
        }

        string? hls = sources.TryGetProperty("hlsUrl", out var hlsEl) ? hlsEl.GetString() : null;
        string? dash = sources.TryGetProperty("dashUrl", out var dashEl) ? dashEl.GetString() : null;
        var manifest = !string.IsNullOrWhiteSpace(hls) ? hls : dash;
        if (string.IsNullOrWhiteSpace(manifest))
        {
            return null;
        }

        return new DirectStreamInfo
        {
            Url = manifest,
            ManifestKind = manifest.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) ? ManifestKind.Hls : ManifestKind.Dash,
            ProviderKind = ProviderKind.Cvh,
            ProviderTitle = option.Provider,
            Translation = option.Translation,
            RequiredHeaders =
            {
                ["User-Agent"] = config.UserAgent,
                ["Referer"] = iframeUrl,
                ["Origin"] = "https://animego.me",
            },
        };
    }

    private static string ReadAttr(string html, string attr)
    {
        foreach (Match match in AttrRegex.Matches(html))
        {
            if (match.Groups["attr"].Value.Equals(attr, StringComparison.OrdinalIgnoreCase))
            {
                return match.Groups["val"].Value;
            }
        }

        return string.Empty;
    }

    private async Task<string> GetTextAsync(string url, string userAgent, string referer, CancellationToken cancellationToken)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("User-Agent", userAgent);
        req.Headers.Add("Accept-Language", "ru,en-US;q=0.9,en;q=0.8");
        if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var refUri))
        {
            req.Headers.Referrer = refUri;
        }

        using var resp = await _httpClient.SendAsync(req, cancellationToken).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            return string.Empty;
        }

        return await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string EnsureAbsolute(string url, string baseUrl)
    {
        if (url.StartsWith("//", StringComparison.Ordinal))
        {
            return "https:" + url;
        }

        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        return $"{baseUrl.TrimEnd('/')}/{url.TrimStart('/')}";
    }
}
