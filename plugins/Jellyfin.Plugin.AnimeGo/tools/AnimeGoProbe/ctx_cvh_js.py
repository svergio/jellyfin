from pathlib import Path
text=Path(r"E:\Jellyfin-AnimeGo\docs\cvh-video-player.umd.js").read_text(encoding='utf-8',errors='ignore')
for needle in ['plapi.cdnvideohub.com/api/v1','plapi.cdnvideohub.com/events','/s2/v2.6.4/frame','data-title-id','publisher-id','priority-voice','api.mycdn.me','api.ok.ru']:
    i=text.find(needle)
    print('\n==',needle,'idx',i)
    if i!=-1:
        print(text[max(0,i-350):i+450])
