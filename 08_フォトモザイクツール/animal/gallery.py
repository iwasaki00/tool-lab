import json,colorsys,sys,html,collections,datetime
from pathlib import Path
from PIL import Image, ImageOps, ImageDraw
base=Path('lab/animal-world')
out=Path('artifacts/animal-world')
reports=out/'reports'
read=lambda f:json.loads(f.read_text('utf-8-sig'))
rows=read(base/'metadata/manifest.json')
n=len(rows)
colors=read(reports/f'colors{n}.json')
groups='野生動物 鳥類 海の生き物 猫 犬 昆虫 小動物 爬虫類・両生類 その他'.split()
cats=dict(zip(read(Path('animal/settings.json'))['categories'],groups))
def classify(rgb):
 r,g,b=[(rgb>>shift&255)/255 for shift in (16,8,0)]
 h,s,v=colorsys.rgb_to_hsv(r,g,b)
 if v<.21:return '黒'
 if s<.15:return '白' if v>.78 else 'グレー'
 h*=360
 if 12<=h<52 and v<.68:return '茶色'
 return next(label for cutoff,label in zip([15,42,70,165,200,255,338,361],['赤','オレンジ','黄色','緑','水色','青','紫','赤']) if h<cutoff)
palette=dict(zip('赤 オレンジ 黄色 緑 青 水色 紫 白 黒 グレー 茶色'.split(),'ef6054 ff9036 f3da6a 71cd90 487ee3 53d1e8 b284e0 fcf9e9 07090a 858a90 a77754'.split()))
byid={a['id']:classify(a['rgb']) for a in colors}
dist=collections.Counter(byid.values())
counts=collections.Counter(a['category'] for a in rows)
stats=dict(n=n,unique=len(set(a['sha256'] for a in rows)),categories=counts,colors=dist,bytes=sum((base/'photos'/(a['id']+'.jpg')).stat().st_size for a in rows))
print(json.dumps(stats,ensure_ascii=False))
(reports/f'stats{n}.json').write_text(json.dumps(stats,ensure_ascii=False,indent=2),'utf8')
if 'stats' in sys.argv:sys.exit()
thumb=base/'previews/thumb';thumb.mkdir(exist_ok=True)
def jpg(id):return '../../../lab/animal-world/photos/'+id+'.jpg'
for i,a in enumerate(rows):
 f=thumb/(a['id']+'.jpg')
 if not f.exists():
  with Image.open(base/'photos'/(a['id']+'.jpg')) as im:ImageOps.fit(im,(320,230)).save(f,quality=83)
 if i%100==0:page=Image.new('RGB',(960,800),'#152122')
 x=i%10*96;y=(i%100)//10*80
 with Image.open(f) as im:page.paste(im.resize((95,68)),(x,y))
 ImageDraw.Draw(page).text((x+2,y+68),str(i+1),fill='white')
 if i%100==99 or i==n-1:page.save(base/'previews'/('sheet%d.jpg'%(i//100)),quality=86)
esc=html.escape
def render(file,title,subtitle,filters,items):
 template=Path('animal/gallery.html').read_text('utf8')
 for k,v in dict(TITLE=title,SUB=subtitle,FILTERS=filters,ITEMS=items).items():template=template.replace('@'+k+'@',v)
 (reports/file).write_text(template,'utf8')
def buttons(opts):return ''.join(f'<button data-filter="{k}">{v}</button>' for k,v in opts.items())
bars=''.join(f'<button data-filter="{k}"><i style="background:#{v}"></i>{k} {dist[k]}</button>' for k,v in palette.items())
strip='<div class="palette">'+''.join(f'<i title="{k} {dist[k]}" style="background:#{v};flex:{dist[k]}"></i>' for k,v in palette.items())+'</div>'
filters=buttons({k:f'{v} {counts[k]}' for k,v in cats.items()})+'<p>素材バンクの平均色で絞り込む</p>'+strip+bars
items=''
for i,a in enumerate(rows):
 id=a['id']
 items+=f"""<article data-type="{a['category']} {byid[id]}"><a href="{jpg(id)}"><img loading="lazy" src="../../../lab/animal-world/previews/thumb/{id}.jpg"></a><b>{i+1}　{esc(a['title'].split(' /')[0])}</b><small>{cats[a['category']]} · {byid[id]} · <a href="{a['source']}" target="_blank" rel="noopener noreferrer">CC0 / {esc(a['login'])} ↗</a></small></article>"""
render('photos.html','動物写真図鑑',f'{n:,} 枚　／　iNaturalist Open Data　·　CC0 1.0　／　写真をクリックして拡大。投稿者名のリンクは外部サイトです。',filters,items)
items=''
for file in sorted(reports.glob('comparison*.json'),key=lambda p:int(p.stem[10:]),reverse=True):
 for a in read(file):
  id=a['id'];p=f"../mosaics/{a['n']}/{a['file']}.jpg";t=a['t'];cols=a['cols']
  crop=p.replace('.jpg','-crop.jpg')
  with Image.open(reports/p) as im:
   x,y=im.width//2,im.height//2
   im.crop((x-240,y-180,x+240,y+180)).save(reports/crop,quality=94)
  policy=a['policy'].replace('STUDIO','STUDIO PRO 70')
  items+=f"""<article class="wide" data-type="{a['n']} {id}"><b>{cols} × {cols*3//4}　·　{policy}　·　{'適応補正' if t<0 else str(t)+'%'}</b><div class="triplet"><a href="{jpg(id)}"><img loading="lazy" src="{jpg(id)}">目標</a><a href="{p}"><img loading="lazy" src="{p}">モザイク</a><a href="{crop}"><img loading="lazy" src="{crop}">中央拡大</a></div><small>素材 {a['n']} 枚　使用 {a['Used']} 種　RMSE {a['Error']:.2f}　SSIM {a['ssim']:.3f}　{a['Milliseconds']} ms</small></article>"""
render('compare.html','モザイク比較室','各画像をクリックで拡大。RMSEはエンジンの色差、SSIMは128×96縮小像の構造類似度。100枚時点の初期試作には選別前の素材を含みます。',buttons({'100':'100枚','500':'500枚','1000':'1,000枚'})+buttons(dict(zip((base/'targets.txt').read_text().split()[:10],'ライオン 猫 犬 象 パンダ キリン カワセミ 熱帯魚 蝶 ウミガメ'.split()))),items)

