using System;
using System.IO;
using System.Text.Json;

namespace Jellyfin.Plugin.AnimeGo.Services;

public class AnimeGoCache
{
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _cacheRoot;

    public AnimeGoCache()
    {
        _cacheRoot = "/data/animego-cache";
        Directory.CreateDirectory(_cacheRoot);
    }

    public bool TryGet<T>(string key, int ttlMinutes, out T? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        value = default;
        var path = GetPath(key);
        if (!File.Exists(path))
        {
            return false;
        }

        var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(path);
        if (age.TotalMinutes > ttlMinutes)
        {
            return false;
        }

        try
        {
            var json = File.ReadAllText(path);
            value = JsonSerializer.Deserialize<T>(json, _jsonOptions);
            return value is not null;
        }
        catch (IOException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public void Set<T>(string key, T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        var path = GetPath(key);
        var json = JsonSerializer.Serialize(value, _jsonOptions);
        File.WriteAllText(path, json);
    }

    public void Invalidate(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var path = GetPath(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string GetPath(string key)
    {
        var safe = string.Join("_", key.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        return Path.Combine(_cacheRoot, safe + ".json");
    }
}
