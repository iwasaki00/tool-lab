"""iNaturalist Open Data. One serial API stream, up to four paced S3 downloads."""
import sys,json,csv,io,hashlib,time,datetime,email.utils,re,os
from pathlib import Path
import requests,numpy as np
from PIL import Image,ImageOps,ImageDraw
cfg=json.loads(Path(sys.argv[2] if len(sys.argv)>2 else 'animal/settings.json').read_text('utf8'))
base=Path(cfg['destination'])
if not base.resolve().is_relative_to(Path('lab').resolve()) or cfg['licenses']!=['cc0']:
 raise SystemExit('Use a destination under lab/ and CC0 only')
if sum(v[0] for v in cfg['categories'].values())!=cfg['count']:raise SystemExit('Category counts must sum to count')
photos,meta,logs,prev=[base/n for n in ['photos','metadata','logs','previews']]
for d in (photos,meta,logs,prev,meta/'queries'):d.mkdir(parents=True,exist_ok=True)
def save(f,x):
 t=f.with_suffix('.tmp')
 t.write_text(json.dumps(x,ensure_ascii=False,indent=1),'utf8')
 t.replace(f)
db=meta/'manifest.json'
rows=json.loads(db.read_text('utf8')) if db.exists() else []
from concurrent.futures import ThreadPoolExecutor
import threading
local=threading.local()
pace=threading.Lock()
next_fetch=0
session=requests.Session()
session.headers.update({'User-Agent':'PhotoMosaicLab-PhotoCollector/1.0 (local educational demo)'})
now=lambda:datetime.datetime.now(datetime.timezone.utc).isoformat()
def log(reason,id):
 with (logs/'events.jsonl').open('a',encoding='utf8') as f:f.write(json.dumps([now(),reason,str(id)])+'\n')
def fetch(url,api=False):
 for i in range(cfg['retries']+1):
  global next_fetch
  if not hasattr(local,'client'):
   local.client=requests.Session()
   local.client.headers.update(session.headers)
  if api:time.sleep(max(1.1,cfg['apiInterval']))
  with pace:
   time.sleep(max(0,next_fetch-time.time()))
   next_fetch=time.time()+max(1.2 if cfg.get('provider')=='commons' else .15,cfg['imageInterval'])
  try:
   r=local.client.get(url,timeout=(10,25),allow_redirects=False)
   if r.status_code==200 and (not api or r.json().get('error',{}).get('code')!='maxlag'):return r
   if r.status_code in (401,403):raise SystemExit('Access denied; stopped')
   if r.status_code not in (429,500,502,503,504,200):log('HTTP '+str(r.status_code),url);return
   h=r.headers.get('Retry-After','')
   wait=float(h) if h.isdigit() else email.utils.parsedate_to_datetime(h).timestamp()-time.time() if h else 60
   with pace:next_fetch=max(next_fetch,time.time()+wait)
   log('backoff',wait)
   time.sleep(max(wait,5*2**i))
  except requests.RequestException as e:log('network',str(e));time.sleep(5*2**i)
 raise SystemExit('Retries exhausted. Resume later.')
def commons(term,page):
 """Only CC0 photos. The caller supplies a real, public contact."""
 import html
 contact=os.environ.get('COMMONS_CONTACT','')
 if not re.fullmatch(r'(?:https://[^\s()]+|[^@\s()]+@[^@\s()]+\.[^@\s()]+)',contact):raise SystemExit('Set COMMONS_CONTACT first')
 session.headers['User-Agent']='PhotoMosaicLab/1.0 ('+contact+')'
 args=dict(action='query',format='json',formatversion=2,maxlag=5,prop='imageinfo',iiprop='url|size|extmetadata',iiurlwidth=cfg['maxSize'])
 if term.startswith('Category:'):
  args.update(generator='categorymembers',gcmtitle=term,gcmtype='file',gcmlimit=24)
 else:
  args.update(generator='search',gsrnamespace=6,gsrsearch=term+' '+cfg['keywords']+' filetype:bitmap',gsrlimit=24)
 for step in range(page):
  url=requests.Request('GET','https://commons.wikimedia.org/w/api.php',params=args).prepare().url
  f=meta/'queries'/(hashlib.sha256(url.encode()).hexdigest()+'.json')
  if not f.exists():
   r=fetch(url,True)
   if not r:return []
   result=r.json()
   if result.get('error'):raise SystemExit(result['error']['code'])
   save(f,result)
  result=json.loads(f.read_text('utf8'))
  if step<page-1 and 'continue' not in result:return []
  args.update(result.get('continue',{}))
 out=[]
 for record in result.get('query',{}).get('pages',[]):
  if not record.get('imageinfo'):continue
  p=record['imageinfo'][0];fields=p.get('extmetadata',{})
  get=lambda key:html.unescape(re.sub('<[^>]*>','',fields.get(key,{}).get('value',''))).strip()
  artist=get('Artist')
  title=record['title']
  if not artist or re.search('unknown|anonymous',artist,re.I) or not title.lower().endswith(('.jpeg','.jpg')):continue
  if get('LicenseShortName')!='CC0' or not re.match(r'https?://creativecommons.org/publicdomain/zero/1.0/?$',get('LicenseUrl')) or get('Restrictions'):continue
  link=p.get('thumburl',p['url'])
  if not link.startswith('https://upload.wikimedia.org/'):continue
  out.append(dict(id=str(record['pageid']),title=title,author=artist,login=artist,source=p['descriptionurl'],observation=p['descriptionurl'],url=link,license='CC0 1.0',licenseUrl='https://creativecommons.org/publicdomain/zero/1.0/',original=[p['width'],p['height']],term=term))
 return out
def search(term,page):
 if cfg.get('provider')=='commons':return commons(term,page)
 args=dict(taxon_name=term,photo_license='cc0',photos='true',per_page=100,page=page,order_by='votes',order='desc')
 if cfg.get('pets') and term in ('Felis catus','Canis familiaris','Canis lupus familiaris'):args.update(captive='true')
 if cfg.get('alive'):args.update(term_id=17,term_value_id=18)
 if cfg['keywords']:args['q']=cfg['keywords']
 url=requests.Request('GET','https://api.inaturalist.org/v1/observations',params=args).prepare().url
 f=meta/'queries'/(hashlib.sha256(url.encode()).hexdigest()+'.json')
 if f.exists():return json.loads(f.read_text('utf8'))
 r=fetch(url,True)
 if not r:return []
 out=[]
 for o in r.json()['results']:
  if not o.get('taxon') or (cfg.get('iconic') and o['taxon'].get('iconic_taxon_name') not in cfg['iconic']):log('taxon',o['id']);continue
  if o.get('flags') or re.search(r'tracks|footprint|scat\b|droppings|feces|skeleton|carcas|deceased|dead|roadkill|carcass|killed|blood|injured|taxiderm|skull|died|corpse|死骸',str(o.get('description') or '')+' '+str(o.get('tags')),re.I) or any(a.get('controlled_value_id')in (19,23,25,26,27,28,30,31,32,35) for a in o.get('annotations',[])):log('content',o['id']);continue
  for p in o['photos']:
   if p.get('license_code')!='cc0' or p.get('hidden') or p.get('flags') or not p.get('original_dimensions') or not re.fullmatch(r'https://inaturalist-open-data\.s3\.amazonaws\.com/photos/\d+/square\.jpg',p['url']):continue
   name=o['user'].get('name') or o['user']['login']
   out.append(dict(id=str(p['id']),title=o['taxon']['name']+' / iNaturalist #'+str(p['id']),author=name,login=o['user']['login'],source='https://www.inaturalist.org/photos/'+str(p['id']),observation='https://www.inaturalist.org/observations/'+str(o['id']),url=p['url'].replace('square.jpg','large.jpg'),license='CC0 1.0',licenseUrl='https://creativecommons.org/publicdomain/zero/1.0/',original=list(map(p['original_dimensions'].get,['width','height'])),term=term))
   break
 save(f,out)
 return out
def publish():
 if not rows:return
 with (meta/'manifest.csv').open('w',encoding='utf-8-sig',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader()
  for a in rows:w.writerow({k:"'"+v if isinstance(v,str) and v.startswith(('=','+','-','@')) else v for k,v in a.items()})
 (meta/'CREDITS.txt').write_text('\n'.join(' | '.join(str(a[k]) for k in ('id','title','author','login','source','license','licenseUrl','sha256','processing')) for a in rows),'utf8')
 if cfg.get('provider')=='commons':
  (meta/'licenses.md').write_text('# Wikimedia Commons\n\n[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) / CREDITS.txt の各ページを確認してください。縮小・JPEG再保存・メタデータ除去。','utf8')
 else:(meta/'licenses.md').write_text('# '+cfg['theme']+'\n\n[iNaturalist Open Data](https://registry.opendata.aws/inaturalist-open-data/) / [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)。写真単位の license_code を確認。author は投稿者名で、撮影者本人かは未確認。title は学名と写真番号による識別名。縮小・JPEG再保存・メタデータ除去、作品で切り抜き・色補正。個別出典は CREDITS.txt。第三者の権利は別途要確認。','utf8')
 n=len(rows);thumb=Image.new('RGB',(900,120*((min(n,100)+5)//6)),'#17202b')
 for i,a in enumerate(rows[-100:]):
  x=i%6*150;y=i//6*120
  with Image.open(photos/(a['id']+'.jpg')) as im:thumb.paste(ImageOps.fit(im,(148,100)),(x,y))
  ImageDraw.Draw(thumb).text((x,y+100),a['id'],fill='white')
 thumb.save(prev/(str(n)+'.jpg'))
def run():
 global rows
 exclude=base/'exclude.txt'
 if exclude.exists():
  banned=set(exclude.read_text('utf8').split())
  for a in rows:
   if a['id'] in banned:
    save(meta/('excluded-'+a['id']+'.json'),a)
    log('visual',a['id'])
  rows=[a for a in rows if a['id'] not in banned]
  save(db,rows)
 target=min(int(sys.argv[1]),cfg['count'])

 seen={a['id'] for a in rows}
 if exclude.exists():seen.update(banned)
 for a in rows:
  if hashlib.sha256((photos/(a['id']+'.jpg')).read_bytes()).hexdigest()!=a['sha256']:raise SystemExit('Missing or changed '+a['id'])
 if target<=len(rows):
  log('finish',len(rows));print('already acquired',len(rows));return
 reject=logs/'reject.txt'
 if reject.exists():seen.update(reject.read_text().split())
 def skip(reason,id):
  log(reason,id)
  with reject.open('a') as f:f.write(id+'\n')
 groups=cfg['categories']
 limits={k:round(v[0]*target/cfg['count']) for k,v in groups.items()}
 for k in groups:
  diff=target-sum(limits.values())
  if diff:limits[k]+=1 if diff>0 else -1
 pool=ThreadPoolExecutor(max_workers=1 if cfg.get('provider')=='commons' else 4)
 pending=[]
 def drain():
  p,job=pending.pop(0)
  id=p['id'];cat=p['category'];term=p['term']
  r=job.result()
  if not r:skip('download',id);return
  try:
   im=ImageOps.exif_transpose(Image.open(io.BytesIO(r.content))).convert('RGB')
   im.thumbnail((cfg['maxSize'],)*2,Image.Resampling.LANCZOS)
   im.info.clear()
  except (ValueError,OSError):skip('decode',id);return
  if max(im.size)<640 or min(im.size)<350:skip('small',id);return
  flat=im.resize((128,128)).convert('L')
  if len(set(flat.getdata()))<80 or np.std(flat)<18 or np.mean(flat)<30:skip('contrast',id);return
  g=np.array(im.convert('L').resize((17,16)),dtype=int)
  dh=int(''.join('1' if x else '0' for x in (g[:,1:]>g[:,:-1]).flat),2)
  if any((dh^int(a['dh'],16)).bit_count()<28 for a in rows):skip('similar',id);return
  buf=io.BytesIO();im.save(buf,'JPEG',quality=92)
  data=buf.getvalue();sha=hashlib.sha256(data).hexdigest()
  if any(a['sha256']==sha for a in rows):skip('duplicate',id);return
  f=photos/(id+'.jpg')
  if f.exists() and f.read_bytes()!=data:raise SystemExit('Photo conflict')
  if not f.exists():
   temp=f.with_suffix('.part');temp.write_bytes(data);temp.rename(f)
  rows.append(dict(p,category=cat,acquired=now(),saved=im.size,sha256=sha,dh=hex(dh),processing='S3 large, auto-orient, fit, JPEG 92, metadata stripped'))
  save(db,rows);print(len(rows),target,cat,term,id,flush=True)
 def total(key,v):return sum(a[key]==v for a in rows)+sum(a[key]==v for a,_ in pending)
 for cat,limit in limits.items():
  terms=groups[cat][1].split('|')
  if target<=100:terms=terms[:6 if cat=='wild' else 4]
  count=lambda:total('category',cat)
  for cycle in range(18 if cat in ('cats','dogs') else 6):
   if count()>=limit:break
   for term in sorted(terms,key=lambda k:total('term',k)):
    if count()>=limit:break
    quota=int(np.ceil(limit/len(terms)))+cycle*3
    if total('term',term)>=quota:continue
    for p in search(term,1+cycle//2):
     if count()>=limit or total('term',term)>=quota:break
     id=p['id']
     if id in seen or any(a['login']==p['login'] and a['category']==cat for a,_ in pending) or sum(a['login']==p['login'] and a['category']==cat for a in rows)>=3:continue
     seen.add(id)
     if p['title'].startswith(('Asteroideae ', 'Camelina ')):skip('taxon',id);continue
     if min(p['original'])<360:skip('small',id);continue
     pending.append((dict(p,category=cat),pool.submit(fetch,p['url'])))
     if len(pending)>=(1 if cfg.get('provider')=='commons' else 6):drain()
   while pending:drain()
 pool.shutdown()
 log('finish',len(rows))
 print('accepted',len(rows),'target',target,'rejections and errors:',logs/'events.jsonl')
 if len(rows)<target:raise SystemExit('Insufficient eligible photos. Review search terms.')
if __name__=='__main__':
 if cfg.get('provider')=='commons' and (base.name=='animal-world' or any('inaturalist.org' in a['source'] for a in rows)):raise SystemExit('Use a separate destination')
 log('start',sys.argv[1])
 try:run()
 finally:publish()
