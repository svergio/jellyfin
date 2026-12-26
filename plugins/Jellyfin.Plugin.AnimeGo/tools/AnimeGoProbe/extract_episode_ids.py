import re, pathlib
p = pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\rezero3279.html")
t = p.read_text(encoding='utf-8', errors='ignore')
ids = re.findall(r'data-episode="(\d+)"', t)
print('episodes', ids[:8])
print('count', len(ids))
