# Validation report: direct stream resolvers

Date: 2026-06-14

## Environment checks

- Plugin build: OK
- Publish to Jellyfin plugins folder: OK
- Jellyfin restart: OK
- Plugin load in logs: `Loaded plugin: AnimeGo Channel 1.0.0.0`

## Re:Zero validation set

Anime: `https://animego.me/anime/re-zhizn-v-al-ternativnom-mire-s-nulya-4-3279`

Test file:
- `docs/validation-rezero-direct.json`

Result snapshot:

| Episode | CVH direct | AniBoom direct | Kodik direct |
|---|---|---|---|
| 42788 | true | true | false |
| 42789 | true | true | false |
| 42790 | false | true | false |

## Interpretation

- Direct manifests are stably resolved for AniBoom in tested episodes.
- CVH resolves direct manifests for most tested episodes; one episode had no successful CVH direct match in this run.
- Kodik direct manifest extraction is not yet stable from static HTTP flow.

## Current plugin behavior

- Resolver router tries providers in configured order (`PreferredProviders`).
- Strict direct mode is enabled by default.
- If no direct stream is resolved for episode/provider chain, channel returns an explicit unavailable item instead of embed URL.
