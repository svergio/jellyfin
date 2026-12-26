import re, pathlib
text=pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\sample-kodik-app-player.js").read_text(encoding='utf-8',errors='ignore')
patterns=[r'https?://[^"\'\s)]+', r'/(?:video|manifest|api|links|stream|player)[^"\'\s)]*', r'd_sign', r'pd_sign', r'ref_sign', r'cloud\.solodcdn[^"\'\s)]*', r'm3u8[^"\'\s)]*', r'mpd[^"\'\s)]*']
for pat in patterns:
 m=re.findall(pat,text)
 uniq=[]
 for x in m:
  if x not in uniq: uniq.append(x)
 print('---',pat,'count',len(uniq))
 for x in uniq[:60]: print(x)
