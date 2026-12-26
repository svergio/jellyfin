import json,re,html,pathlib
for p in pathlib.Path(r"E:\Jellyfin-AnimeGo\docs").glob("rezero-*.json"):
    obj=json.loads(p.read_text(encoding='utf-8-sig'))
    c=obj['data']['content']
    c=html.unescape(c)
    players=re.findall(r'data-player="([^"]+)"', c)
    tr=re.findall(r'data-translation-title="([^"]+)"', c)
    prov=re.findall(r'data-provider-title="([^"]+)"', c)
    print(p.name, 'players', len(players), 'providers', sorted(set(prov))[:6])
    print('sample players:', players[:5])
    print('sample tr:', tr[:8])
