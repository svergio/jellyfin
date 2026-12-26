using System;
using System.Net.Http;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.AnimeGo.Configuration;
using Jellyfin.Plugin.AnimeGo.Models;

namespace Jellyfin.Plugin.AnimeGo.Resolvers;

public class AniBoomStreamResolver : IStreamResolver
{
    private static readonly Regex ParametersRegex = new("data-parameters=\"(?<json>[^\"]+)\"", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly HttpClient _httpClient;

    public AniBoomStreamResolver()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
    }

    public ProviderKind ProviderKind => ProviderKind.AniBoom;

    public bool CanResolve(AnimeGoVideoOption option)
    {
        return option.ProviderKind == ProviderKind.AniBoom
            || option.PlayerUrl.Contains("aniboom.one", StringComparison.OrdinalIgnoreCase)
            || option.Provider.Contains("AniBoom", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<DirectStreamInfo?> ResolveAsync(AnimeGoVideoOption option, PluginConfiguration config, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, config.ResolverTimeoutSec)));

        var embedUrl = EnsureAbsolute(option.PlayerUrl, "https://aniboom.one");
        var html = await GetTextAsync(embedUrl, config.UserAgent, config.BaseUrl, cts.Token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var match = ParametersRegex.Match(html);
        if (!match.Success)
        {
            return null;
        }

        var raw = WebUtility.HtmlDecode(match.Groups["json"].Value);
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;

        var hlsRaw = root.TryGetProperty("hls", out var hlsEl) ? hlsEl.GetString() : null;
        var dashRaw = root.TryGetProperty("dash", out var dashEl) ? dashEl.GetString() : null;

        string? hls = ExtractSrcFromJsonString(hlsRaw);
        string? dash = ExtractSrcFromJsonString(dashRaw);

        var manifest = !string.IsNullOrWhiteSpace(hls) ? hls : dash;
        if (string.IsNullOrWhiteSpace(manifest))
        {
            return null;
        }

        return new DirectStreamInfo
        {
            Url = manifest,
            ManifestKind = manifest.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) ? ManifestKind.Hls : ManifestKind.Dash,
            ProviderKind = ProviderKind.AniBoom,
            ProviderTitle = option.Provider,
            Translation = option.Translation,
            RequiredHeaders =
            {
                ["User-Agent"] = config.UserAgent,
                ["Referer"] = embedUrl,
                ["Origin"] = "https://aniboom.one",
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

    private static string? ExtractSrcFromJsonString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.TryGetProperty("src", out var srcEl) ? srcEl.GetString() : null;
    }
}
