import json,re,pathlib
p=pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\rezero42791-player.json")
obj=json.loads(p.read_text(encoding='utf-8-sig'))
html=obj['data']['content']
providers=re.findall(r'data-provider-title="([^"]+)"', html)
translations=re.findall(r'data-translation-title="([^"]+)"', html)
players=re.findall(r'data-player="([^"]+)"', html)
print('providers', sorted(set(providers)))
print('translations_count', len(translations), 'sample', translations[:8])
print('player_sample', players[:3])
