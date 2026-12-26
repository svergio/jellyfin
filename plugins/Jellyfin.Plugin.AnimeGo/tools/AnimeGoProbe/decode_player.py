import json, pathlib
src=pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\sample-player-videos-42482.json")
out=pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\sample-player-videos-42482.html")
obj=json.loads(src.read_text(encoding='utf-8-sig'))
out.write_text(obj['data']['content'],encoding='utf-8')
print(out)
