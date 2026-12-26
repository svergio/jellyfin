import json,re,pathlib
p=pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\sample-player-videos-42482.json")
obj=json.loads(p.read_text(encoding='utf-8-sig'))
c=obj['data']['content']
print('len',len(c))
patterns=[r'https?://[^"\']+', r'data-video="([^"]+)"', r'data-player="([^"]+)"', r'data-url="([^"]+)"', r'data-src="([^"]+)"', r'data-id="([^"]+)"', r'data-code="([^"]+)"']
for pat in patterns:
    m=re.findall(pat,c)
    print(pat, len(m))
    if m:
        print(m[:8])
