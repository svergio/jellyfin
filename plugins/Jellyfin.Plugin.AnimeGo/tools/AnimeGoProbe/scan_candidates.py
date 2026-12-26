import re, json, urllib.request
ua={'User-Agent':'Mozilla/5.0','Accept-Language':'ru,en;q=0.9'}
root='https://animego.me/anime'
html=urllib.request.urlopen(urllib.request.Request(root,headers=ua),timeout=30).read().decode('utf-8','replace')
links=[]
for m in re.findall(r'href="([^"]+)"',html):
    if m.startswith('/anime/') and re.search(r'-\d+$',m):
        url='https://animego.me'+m
        if url not in links:
            links.append(url)
for url in links[:15]:
    aid=re.search(r'-(\d+)$',url)
    if not aid:
        continue
    aid=aid.group(1)
    try:
        req=urllib.request.Request(f'https://animego.me/player/{aid}',headers={**ua,'X-Requested-With':'XMLHttpRequest','Referer':url})
        txt=urllib.request.urlopen(req,timeout=25).read().decode('utf-8','replace')
        has='/player/videos/' in txt
        dmatch=re.search(r'data-default=\\u0022([^\\]+)\\u0022',txt)
        default=dmatch.group(1) if dmatch else ''
        print(url,'| hasVideoUrl=',has,'| default=',default[:120])
    except Exception as e:
        print(url,'| ERR',e)
