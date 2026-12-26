import json,re,html,urllib.request,urllib.parse
UA='Mozilla/5.0'
ANIME='https://animego.me/anime/re-zhizn-v-al-ternativnom-mire-s-nulya-4-3279'
EPISODES=['42788','42789','42790']

def get(url, referer='', xhr=False):
    req=urllib.request.Request(url)
    req.add_header('User-Agent',UA)
    if referer: req.add_header('Referer',referer)
    if xhr: req.add_header('X-Requested-With','XMLHttpRequest')
    with urllib.request.urlopen(req,timeout=30) as r:
        return r.read().decode('utf-8','replace')

results=[]
for ep in EPISODES:
    body=get(f'https://animego.me/player/videos/{ep}', referer=ANIME, xhr=True)
    payload=json.loads(body)
    content=html.unescape(payload.get('data',{}).get('content',''))
    links=[]
    for m in re.findall(r'data-player="([^"]+)"[^>]*data-provider-title="([^"]*)"[^>]*data-translation-title="([^"]*)"',content,re.I):
        p,prov,tr=m
        p=p.replace('&amp;','&')
        if p.startswith('//'): p='https:'+p
        links.append((p,prov,tr))

    cvh_ok=False; aniboom_ok=False; kodik_ok=False
    for p,prov,tr in links:
        try:
            if 'cdn-iframe' in p:
                iframe=get(p,referer=ANIME)
                attrs=dict(re.findall(r'(data-title-id|data-publisher-id|data-aggregator|season|episode|priority-voice)="([^"]*)"',iframe,re.I))
                playlist=f"https://plapi.cdnvideohub.com/api/v1/player/sv/playlist?pub={urllib.parse.quote(attrs.get('data-publisher-id',''))}&id={urllib.parse.quote(attrs.get('data-title-id',''))}&aggr={urllib.parse.quote(attrs.get('data-aggregator',''))}"
                pl=json.loads(get(playlist,referer=p))
                vk=''
                for item in pl.get('items',[]):
                    if str(item.get('season'))==attrs.get('season') and str(item.get('episode'))==attrs.get('episode'):
                        if attrs.get('priority-voice','').lower() in str(item.get('voiceStudio','')).lower():
                            vk=str(item.get('vkId')); break
                if not vk and pl.get('items'): vk=str(pl['items'][0].get('vkId',''))
                if vk:
                    v=json.loads(get(f'https://plapi.cdnvideohub.com/api/v1/player/sv/video/{vk}',referer=p))
                    src=v.get('sources',{}).get('hlsUrl') or v.get('sources',{}).get('dashUrl')
                    if src and ('m3u8' in src or 'type=1' in src or 'type=2' in src):
                        cvh_ok=True
            elif 'aniboom.one' in p:
                emb=get(p,referer=ANIME)
                m=re.search(r'data-parameters="([^"]+)"',emb,re.I)
                if m:
                    d=json.loads(html.unescape(m.group(1)))
                    src=''
                    if d.get('hls'):
                        src=json.loads(d['hls']).get('src','')
                    if not src and d.get('dash'):
                        src=json.loads(d['dash']).get('src','')
                    if src and ('.m3u8' in src or '.mpd' in src):
                        aniboom_ok=True
            elif 'kodik' in p:
                h=get(p,referer=ANIME)
                if re.search(r'https?://[^"\']+(?:\.m3u8|\.mpd)[^"\']*',h,re.I):
                    kodik_ok=True
        except Exception:
            pass
    results.append({'episode':ep,'cvh_direct':cvh_ok,'aniboom_direct':aniboom_ok,'kodik_direct':kodik_ok,'options':len(links)})

print(json.dumps({'anime':ANIME,'results':results},ensure_ascii=False,indent=2))
