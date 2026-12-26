using System;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.AnimeGo.Configuration;
using Jellyfin.Plugin.AnimeGo.Models;

namespace Jellyfin.Plugin.AnimeGo.Resolvers;

public class KodikStreamResolver : IStreamResolver
{
    private static readonly Regex ManifestRegex = new(@"https?:\/\/[^""'\s]+(\.m3u8|\.mpd)[^""'\s]*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly HttpClient _httpClient;

    public KodikStreamResolver()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
    }

    public ProviderKind ProviderKind => ProviderKind.Kodik;

    public bool CanResolve(AnimeGoVideoOption option)
    {
        return option.ProviderKind == ProviderKind.Kodik
            || option.PlayerUrl.Contains("kodik", StringComparison.OrdinalIgnoreCase)
            || option.Provider.Contains("Kodik", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<DirectStreamInfo?> ResolveAsync(AnimeGoVideoOption option, PluginConfiguration config, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, config.ResolverTimeoutSec)));

        var pageUrl = EnsureAbsolute(option.PlayerUrl, "https://kodikplayer.com");
        var html = await GetTextAsync(pageUrl, config.UserAgent, config.BaseUrl, cts.Token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        // Best-effort: extract explicit manifest URLs if provider exposes them in the HTML.
        var manifestMatch = ManifestRegex.Match(html);
        if (!manifestMatch.Success)
        {
            return null;
        }

        var manifestUrl = manifestMatch.Value;
        return new DirectStreamInfo
        {
            Url = manifestUrl,
            ManifestKind = manifestUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) ? ManifestKind.Hls : ManifestKind.Dash,
            ProviderKind = ProviderKind.Kodik,
            ProviderTitle = option.Provider,
            Translation = option.Translation,
            RequiredHeaders =
            {
                ["User-Agent"] = config.UserAgent,
                ["Referer"] = pageUrl,
                ["Origin"] = "https://kodikplayer.com",
            },
        };
    }

    private async Task<string> GetTextAsync(string url, string userAgent, string referer, CancellationToken cancellationToken)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("User-Agent", userAgent);
        req.Headers.Add("Accept-Language", "ru,en-US;q=0.9,en;q=0.8");
        if (Uri.TryCreate(referer, UriKind.Absolute, out var refUri))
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
