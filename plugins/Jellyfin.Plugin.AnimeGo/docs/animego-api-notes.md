# AnimeGo parsing notes (2026-06-14)

## Probe artifacts

- `docs/animego-probe-output.json`
- `docs/sample-anime-page.html`
- `docs/sample-player-3288-xhr.html`
- `docs/sample-player-videos-42482.json`
- `tools/AnimeGoProbe/probe.py`

## Confirmed flow

1. Open anime page:
   - Example: `https://animego.me/anime/mech-i-zhezl-vistorii-2-3288`
2. Extract:
   - `animeId` from slug suffix (`3288`)
   - `episodeId` values from page blocks with `data-episode="..."`
3. Request player payload with XHR header:
   - `GET /player/{animeId}`
   - Required: `X-Requested-With: XMLHttpRequest`, `Referer: anime page`
4. Request episode payload with XHR header:
   - `GET /player/videos/{episodeId}`
   - Required: `X-Requested-With: XMLHttpRequest`, `Referer: anime page`
5. Parse `data.content` HTML from JSON and extract `data-player` attributes.

## What we extracted

- `/player/{animeId}` returns JSON (`status=success`) with HTML in `data.content`.
- `/player/videos/{episodeId}` returns JSON with dubbing/player tabs.
- `data-player` includes provider URLs like:
  - `//kodikplayer.com/seria/1610777/.../720p?...`
  - `//kodikplayer.com/seria/1610728/.../720p?...`
- Direct `m3u8` links are not present at this stage in the response.

## Integration implications for Jellyfin Channel plugin

- AnimeGo itself currently returns provider embed URLs, not direct media stream URLs.
- Jellyfin channel item should store:
  - `EpisodeId`
  - selected dubbing/provider
  - provider URL (`data-player`)
- For playback there are two fallback strategies:
  1. Return provider URL directly and rely on client/web playback.
  2. Resolve provider URL to direct stream URL in a dedicated resolver (future task).

## Known caveats

- XHR endpoints return 404/empty without required headers.
- Player payload may return `data-default=[]` for some titles/regions/providers.
- Site markup and endpoint behavior can change without notice.
