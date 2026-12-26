import re, pathlib
text=pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\cvh-video-player.umd.js").read_text(encoding='utf-8',errors='ignore')
patterns=[r'https?://[^"\'\s)]+', r'//[^"\'\s)]+', r'/api[^"\'\s)]+', r'cdnvideohub[^"\'\s)]+', r'okcdn[^"\'\s)]+', r'm3u8[^"\'\s)]*', r'mpd[^"\'\s)]*']
for pat in patterns:
    m=re.findall(pat,text)
    uniq=[]
    for x in m:
        if x not in uniq:
            uniq.append(x)
    print('---',pat,'count',len(uniq))
    for x in uniq[:40]:
        print(x)
