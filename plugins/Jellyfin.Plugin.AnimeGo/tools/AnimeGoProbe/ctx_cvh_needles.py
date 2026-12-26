from pathlib import Path
text=Path(r"E:\Jellyfin-AnimeGo\docs\cvh-video-player.umd.js").read_text(encoding='utf-8',errors='ignore')
needles=['playerSvVideoVkIdGet','playerSeasonsGet','playerEpisode','publisherId','titleId','voice','videos[0]','player.cdnvideohub.com/s2/v2.6.4/frame','new Zy.VkApi']
for n in needles:
    start=0
    print('\n###',n)
    for k in range(3):
        i=text.find(n,start)
        if i==-1: break
        print('idx',i)
        print(text[max(0,i-240):i+420])
        start=i+len(n)
