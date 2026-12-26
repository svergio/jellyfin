#!/usr/bin/env python3
import argparse
import json
import re
import sys
import urllib.error
import urllib.parse
import urllib.request
from dataclasses import asdict, dataclass
from typing import List
from html import unescape


DEFAULT_UA = (
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
    "AppleWebKit/537.36 (KHTML, like Gecko) "
    "Chrome/126.0.0.0 Safari/537.36"
)


@dataclass
class ProbeResult:
    url: str
    status: int
    final_url: str
    title: str
    anime_links: List[str]
    episode_links: List[str]
    iframe_links: List[str]
    m3u8_links: List[str]
    mp4_links: List[str]
    json_hints: List[str]
    anime_id: str
    player_endpoint: str
    player_status: int
    player_has_default_data: bool
    schedule_episode_ids: List[str]
    player_video_probe: List[dict]
    provider_links: List[dict]
    direct_manifest_candidates: List[str]


def uniq(items: List[str]) -> List[str]:
    out = []
    seen = set()
    for item in items:
        if item not in seen:
            seen.add(item)
            out.append(item)
    return out


def fetch(url: str, user_agent: str, referer: str = "", xhr: bool = False):
    req = urllib.request.Request(url)
    req.add_header("User-Agent", user_agent)
    req.add_header("Accept", "text/html,application/json;q=0.9,*/*;q=0.8")
    req.add_header("Accept-Language", "ru,en-US;q=0.9,en;q=0.8")
    if referer:
        req.add_header("Referer", referer)
    if xhr:
        req.add_header("X-Requested-With", "XMLHttpRequest")
    with urllib.request.urlopen(req, timeout=30) as resp:
        body = resp.read().decode("utf-8", errors="replace")
        return resp.status, resp.geturl(), body


def probe_page(url: str, user_agent: str, referer: str = "") -> ProbeResult:
    status, final_url, body = fetch(url, user_agent, referer=referer)

    title_match = re.search(r"<title>(.*?)</title>", body, re.I | re.S)
    title = title_match.group(1).strip() if title_match else ""

    hrefs = re.findall(r'href=["\']([^"\']+)["\']', body, re.I)
    srcs = re.findall(r'src=["\']([^"\']+)["\']', body, re.I)

    anime_links = []
    episode_links = []
    iframe_links = []
    for val in hrefs + srcs:
        if val.startswith("//"):
            val = "https:" + val
        if val.startswith("/"):
            val = urllib.parse.urljoin(final_url, val)
        if "/anime/" in val:
            anime_links.append(val)
        if "episode" in val or "/ep-" in val:
            episode_links.append(val)
        if "iframe" in val or "player" in val or "video" in val:
            iframe_links.append(val)

    m3u8_links = re.findall(r'https?://[^"\']+\.m3u8[^"\']*', body, re.I)
    mp4_links = re.findall(r'https?://[^"\']+\.mp4[^"\']*', body, re.I)

    json_hints = re.findall(
        r'"(?:file|src|hls|playlist|manifest|dash|stream)"\s*:\s*"([^"]+)"',
        body,
        re.I,
    )

    anime_id_match = re.search(r"-([0-9]+)(?:#.*)?$", urllib.parse.urlparse(final_url).path)
    anime_id = anime_id_match.group(1) if anime_id_match else ""
    player_endpoint = ""
    player_status = 0
    player_has_default_data = False
    player_video_probe = []
    provider_links = []
    direct_manifest_candidates = []

    if anime_id:
        player_endpoint = urllib.parse.urljoin(final_url, f"/player/{anime_id}")
        try:
            p_status, _, p_body = fetch(
                player_endpoint, user_agent, referer=final_url, xhr=True
            )
            player_status = p_status
            player_has_default_data = "data-default=\\u0022[]\\u0022" not in p_body
        except Exception:
            player_status = 0

    schedule_episode_ids = uniq(
        re.findall(r'data-episode=["\']([0-9]+)["\']', body, re.I)
    )[:10]

    for episode_id in schedule_episode_ids[:3]:
        video_endpoint = urllib.parse.urljoin(final_url, f"/player/videos/{episode_id}")
        probe_item = {"episode_id": episode_id, "url": video_endpoint}
        try:
            v_status, _, v_body = fetch(
                video_endpoint, user_agent, referer=final_url, xhr=True
            )
            probe_item["status"] = v_status
            try:
                payload = json.loads(v_body)
                content = unescape(payload.get("data", {}).get("content", ""))
                for match in re.findall(
                    r'data-player="(?P<player>[^"]+)"[^>]*data-provider-title="(?P<provider>[^"]*)"[^>]*data-translation-title="(?P<translation>[^"]*)"',
                    content,
                    re.I,
                ):
                    player, provider, translation = match
                    normalized = player.replace("&amp;", "&")
                    if normalized.startswith("//"):
                        normalized = "https:" + normalized
                    provider_links.append(
                        {
                            "episode_id": episode_id,
                            "provider": provider,
                            "translation": translation,
                            "player": normalized,
                        }
                    )

                # Quick direct-manifest hints from provider links and payload HTML.
                direct_manifest_candidates.extend(
                    re.findall(r'https?://[^"\']+(?:\.m3u8|\.mpd)[^"\']*', content, re.I)
                )
            except Exception:
                pass
        except urllib.error.HTTPError as exc:
            probe_item["status"] = exc.code
        except Exception as exc:
            probe_item["error"] = str(exc)
        player_video_probe.append(probe_item)

    return ProbeResult(
        url=url,
        status=status,
        final_url=final_url,
        title=title,
        anime_links=uniq(anime_links)[:20],
        episode_links=uniq(episode_links)[:20],
        iframe_links=uniq(iframe_links)[:20],
        m3u8_links=uniq(m3u8_links)[:20],
        mp4_links=uniq(mp4_links)[:20],
        json_hints=uniq(json_hints)[:20],
        anime_id=anime_id,
        player_endpoint=player_endpoint,
        player_status=player_status,
        player_has_default_data=player_has_default_data,
        schedule_episode_ids=schedule_episode_ids,
        player_video_probe=player_video_probe,
        provider_links=[
            json.loads(x)
            for x in uniq(
                [json.dumps(item, ensure_ascii=False, sort_keys=True) for item in provider_links]
            )[:40]
        ],
        direct_manifest_candidates=uniq(direct_manifest_candidates)[:40],
    )


def main() -> int:
    parser = argparse.ArgumentParser(description="Probe AnimeGo pages for parsing signals.")
    parser.add_argument(
        "--url",
        action="append",
        required=True,
        help="URL to probe (can be repeated).",
    )
    parser.add_argument("--ua", default=DEFAULT_UA, help="User-Agent header.")
    parser.add_argument("--referer", default="", help="Referer header.")
    parser.add_argument("--out", default="", help="Optional output JSON path.")
    args = parser.parse_args()

    results = []
    for url in args.url:
        try:
            result = probe_page(url, user_agent=args.ua, referer=args.referer)
            results.append(asdict(result))
        except urllib.error.HTTPError as exc:
            results.append(
                {
                    "url": url,
                    "error": f"HTTPError {exc.code}",
                    "reason": str(exc.reason),
                }
            )
        except Exception as exc:
            results.append({"url": url, "error": str(exc)})

    payload = {"results": results}
    text = json.dumps(payload, ensure_ascii=False, indent=2)
    print(text)

    if args.out:
        with open(args.out, "w", encoding="utf-8") as fh:
            fh.write(text + "\n")

    return 0


if __name__ == "__main__":
    sys.exit(main())
