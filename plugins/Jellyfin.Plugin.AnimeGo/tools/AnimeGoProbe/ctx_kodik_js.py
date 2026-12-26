from pathlib import Path
text=Path(r"E:\Jellyfin-AnimeGo\docs\sample-kodik-app.js").read_text(encoding='utf-8',errors='ignore')
for needle in ['manifests={hls:e.link}','manifest:t,d:domain,d_sign:d_sign,pd:pd,pd_sign:pd_sign,ref:ref,ref_sign:ref_sign','original_manifest','kodik_player_api','storage.html','link','episodes']:
 i=text.find(needle)
 print('\n==',needle,'idx',i)
 if i!=-1:
  print(text[max(0,i-350):i+700])
