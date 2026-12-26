from pathlib import Path
text=Path(r"E:\Jellyfin-AnimeGo\docs\cvh-video-player.umd.js").read_text(encoding='utf-8',errors='ignore')
needle='playerSvPlaylistGet'
start=0
for _ in range(4):
    i=text.find(needle,start)
    if i==-1: break
    print('idx',i)
    print(text[max(0,i-280):i+700])
    start=i+len(needle)
