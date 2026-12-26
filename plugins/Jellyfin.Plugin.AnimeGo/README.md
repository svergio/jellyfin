# Jellyfin + AnimeGo Channel

## Layout (MainWL)

- Fork & plugin source: `/mnt/d/.TOOLS/services/jellyfin/plugins/Jellyfin.Plugin.AnimeGo`
- Production compose & runtime data: `/mnt/d/.DEPLOY/jellyfin`
- CLI docs: `/mnt/d/.CLI/jellyfin`

## Start Jellyfin

```bash
docker compose -f /mnt/d/.DEPLOY/jellyfin/docker-compose.yml up -d
```

Server URL (loopback): `http://127.0.0.1:8096`

## Build & deploy AnimeGo plugin

Built with .NET 8 SDK container (low parallelism `-m:2`):

```bash
docker run --rm \
  -v /mnt/d/.TOOLS/services/jellyfin/plugins:/src \
  -v /mnt/d/.DEPLOY/jellyfin/plugins/AnimeGoChannel:/out \
  -w /src/Jellyfin.Plugin.AnimeGo \
  mcr.microsoft.com/dotnet/sdk:8.0 \
  dotnet publish Jellyfin.Plugin.AnimeGo.csproj -c Release -m:2 -o /out
docker restart jellyfin
```

After restart, the plugin appears in Dashboard as **AnimeGo Channel**.

## Probe tools

- `tools/AnimeGoProbe/probe.py` — checks catalog and player endpoints.
- Notes: `docs/animego-api-notes.md`, `docs/validation-report-2026-06-14.md`.

## Current playback limitation

AnimeGo endpoint returns provider URLs (Kodik/AniBoom/CVH). Catalog and episode traversal work, while Kodik direct playback can still be unstable and may require stream resolver updates.
