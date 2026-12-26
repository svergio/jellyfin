using System.Collections.Generic;

namespace Jellyfin.Plugin.AnimeGo.Models;

public enum ProviderKind
{
    Unknown,
    Cvh,
    Kodik,
    AniBoom
}

public enum ManifestKind
{
    Unknown,
    Hls,
    Dash
}

public class AnimeGoCatalogItem
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;
}

public class AnimeGoEpisode
{
    public string EpisodeId { get; set; } = string.Empty;

    public int Number { get; set; }

    public string Title { get; set; } = string.Empty;
}

public class AnimeGoVideoOption
{
    public ProviderKind ProviderKind { get; set; } = ProviderKind.Unknown;

    public string Translation { get; set; } = string.Empty;

    public string Provider { get; set; } = string.Empty;

    public string PlayerUrl { get; set; } = string.Empty;

    public int Priority { get; set; }
}

public class AnimeGoEpisodePayload
{
    public string EpisodeId { get; set; } = string.Empty;

    public List<AnimeGoVideoOption> Options { get; set; } = [];
}

public class DirectStreamInfo
{
    public string Url { get; set; } = string.Empty;

    public ManifestKind ManifestKind { get; set; } = ManifestKind.Unknown;

    public ProviderKind ProviderKind { get; set; } = ProviderKind.Unknown;

    public string ProviderTitle { get; set; } = string.Empty;

    public string Translation { get; set; } = string.Empty;

    public Dictionary<string, string> RequiredHeaders { get; set; } = new();
}
