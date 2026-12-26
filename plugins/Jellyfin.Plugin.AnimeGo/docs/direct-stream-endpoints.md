# AnimeGo direct-stream endpoint discovery

Date: 2026-06-14

## Source page

- Anime page: `https://animego.me/anime/re-zhizn-v-al-ternativnom-mire-s-nulya-4-3279`
- Episode payload endpoint: `GET /player/videos/{episodeId}` with headers:
  - `X-Requested-With: XMLHttpRequest`
  - `Referer: anime page`

## Provider links returned by AnimeGo

From `data-player` in episode payload:

- CVH: `//animego.me/cdn-iframe/{titleId}/{voice}/{season}/{episode}`
- AniBoom: `//aniboom.one/embed/{id}?episode={n}&translation={id}&parent=...`
- Kodik: `//kodikplayer.com/seria/{id}/{hash}/720p?...`

## CVH resolved chain (direct stream confirmed)

1. Open CVH iframe URL (`animego.me/cdn-iframe/...`).
2. Parse attributes:
   - `data-title-id`
   - `data-publisher-id`
   - `data-aggregator`
   - `season`
   - `episode`
   - `priority-voice`
3. Call playlist API:
   - `GET https://plapi.cdnvideohub.com/api/v1/player/sv/playlist?pub={pub}&id={titleId}&aggr={aggregator}`
4. Pick item by season/episode/voice, get `vkId`.
5. Call video API:
   - `GET https://plapi.cdnvideohub.com/api/v1/player/sv/video/{vkId}`
6. Use:
   - `sources.hlsUrl` (preferred)
   - fallback `sources.dashUrl`

## AniBoom resolved chain (direct stream confirmed)

1. Open AniBoom embed URL.
2. Parse `<video ... data-parameters="...">`.
3. HTML-decode then parse JSON.
4. Read manifest sources:
   - `hls` JSON string -> `src` (`master.m3u8`)
   - fallback `dash` JSON string -> `src` (`.mpd`)

## Kodik status

- Direct API endpoint for manifest was not identified from static requests.
- JS is obfuscated/minified and appears to build manifests dynamically.
- For now resolver supports best-effort extraction from visible `m3u8/mpd` in page HTML and fails closed if nothing is found.

## Mandatory request headers

- AnimeGo XHR endpoints:
  - `User-Agent`
  - `Referer: anime page`
  - `X-Requested-With: XMLHttpRequest`
- Provider fetches:
  - `User-Agent`
  - `Referer: provider/player page`
  - optional `Origin` matching provider domain when needed
