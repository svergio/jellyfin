import re, pathlib
text=pathlib.Path(r"E:\Jellyfin-AnimeGo\docs\sample-kodik-app.js").read_text(encoding='utf-8',errors='ignore')
patterns=[r'https?://[^"\'\s)]+', r'//[^"\'\s)]+', r'/api[^"\'\s)]+', r'kodik[^"\'\s)]+', r'm3u8[^"\'\s)]*', r'mpd[^"\'\s)]*', r'manifest[^"\'\s)]*']
for pat in patterns:
 m=re.findall(pat,text)
 uniq=[]
 for x in m:
  if x not in uniq: uniq.append(x)
 print('---',pat,len(uniq))
 for x in uniq[:50]: print(x)
