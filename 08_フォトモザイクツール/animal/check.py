import json,sys,hashlib,datetime,collections,csv
from pathlib import Path
from PIL import Image
base=Path('lab/animal-world')
out=Path('artifacts/animal-world')
web=out/'web'
reports=out/'reports'
read=lambda f:json.loads(f.read_text('utf-8-sig'))
m=read(base/'metadata/manifest.json')
byhash={a['sha256']:a for a in m}
assert len(byhash)==len(m)==1000 and len({a['id'] for a in m})==1000
for a in m:
 f=base/'photos'/(a['id']+'.jpg')
 assert hashlib.sha256(f.read_bytes()).hexdigest()==a['sha256'] and a['license']=='CC0 1.0'
 with Image.open(f) as im:assert not im.getexif() and list(im.size)==a['saved'] and max(im.size)<=1024
cfg=read(Path('animal/settings.json'))
assert collections.Counter(a['category'] for a in m)=={k:v[0] for k,v in cfg['categories'].items()}
sums=read(web/'checksums.json')
for name,expected in sums.items():
 assert Path(name).name==name and hashlib.sha256((web/name).read_bytes()).hexdigest()==expected.lower()
index=read(web/'manifest.json')
keys={w['id']:w['target'] for w in index['works']}
assert len(keys)==len(set(keys.values()))==100 and set(keys.values())<=byhash.keys()
edges={};used=set();total=links=selfs=0
with (reports/'works.csv').open('w',encoding='utf-8-sig',newline='') as f:
 write=csv.writer(f).writerow
 write(['work','target','photo','observation','used','links','self','unique destinations','layout'])
 for w in index['works']:
  a=byhash[w['target']];cells=read(web/w['map'])['layout']['Cells']
  materials=set(c['MaterialId'] for c in cells)
  assert materials<=byhash.keys()
  used.update(materials)
  dest=[c['NextWorkId'] for c in cells if c['NextWorkId']]
  assert all(keys[c['NextWorkId']]==c['MaterialId'] for c in cells if c['NextWorkId'])
  edges[w['id']]=set(dest)
  total+=len(cells);links+=len(dest);selfs+=dest.count(w['id'])
  write([w['id'],a['title'],a['id'],a['observation'],len(materials),len(dest),dest.count(w['id']),len(set(dest)),w['map']])
def reachable(start):
 seen=set();stack=[start]
 while stack:
  v=stack.pop()
  if v not in seen:seen.add(v);stack.extend(edges[v]-seen)
 return len(seen)
reach=[reachable(k) for k in keys]
events=[json.loads(l) for l in (base/'logs/events.jsonl').read_text('utf8').splitlines()]
seconds=0
for t,k,v in events:
 t=datetime.datetime.fromisoformat(t)
 if k=='start':start=t
 if k=='finish':seconds+=(t-start).total_seconds()
stat=dict(checksums=len(sums),works=len(keys),reached=reachable(index['start']),minReached=min(reach),minDestinations=min(map(len,edges.values())),tiles=total,links=links,linkRate=links/total,selfs=selfs,used=len(used),webBytes=sum(p.stat().st_size for p in web.rglob('*') if p.is_file()),acquisitionSeconds=round(seconds),events=collections.Counter(k for t,k,v in events),taxa=len({a['title'].split(' /')[0] for a in m}))
(reports/'verification.json').write_text(json.dumps(stat,indent=2),'utf8')
# The editor keeps automatic links separately until export. Report the actual Web links.
world=read(reports/'world.json')
world.update(tiles=total,links=links,self=selfs)
(reports/'world.json').write_text(json.dumps(world,ensure_ascii=False,indent=2),'utf8')
print(stat)
assert min(reach)==100

