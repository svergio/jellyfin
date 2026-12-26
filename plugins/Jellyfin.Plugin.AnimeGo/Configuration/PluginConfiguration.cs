using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.AnimeGo.Configuration;

/// <summary>
/// The configuration options.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    public PluginConfiguration()
    {
        BaseUrl = "https://animego.me";
        PreferredDubbing = string.Empty;
        PreferredProviders = "Cvh,AniBoom,Kodik";
        UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";
        CacheTtlMinutes = 120;
        StreamCacheTtlMinutes = 5;
        ResolverTimeoutSec = 20;
        RetryCount = 2;
        StrictDirectStreamOnly = true;
        EnableSearch = true;
    }

    public string BaseUrl { get; set; }

    public string PreferredDubbing { get; set; }

    public string UserAgent { get; set; }

    public int CacheTtlMinutes { get; set; }

    public int StreamCacheTtlMinutes { get; set; }

    public int ResolverTimeoutSec { get; set; }

    public int RetryCount { get; set; }

    public bool StrictDirectStreamOnly { get; set; }

    public string PreferredProviders { get; set; }

    public bool EnableSearch { get; set; }
}
