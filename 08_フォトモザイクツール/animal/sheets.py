import json,sys
from pathlib import Path
from PIL import Image,ImageOps,ImageDraw
base=Path('lab/animal-world')
rows=json.loads((base/'metadata/manifest.json').read_text('utf8'))
for i,a in enumerate(rows):
 if i%100==0:page=Image.new('RGB',(840,690),'#152122')
 x=i%10*84;y=(i%100)//10*69
 with Image.open(base/'photos'/(a['id']+'.jpg')) as im:
  im.draft('RGB',(120,90));page.paste(ImageOps.pad(im,(83,56)),(x,y))
 ImageDraw.Draw(page).text((x+2,y+56),str(i+1),fill='white')
 if i%100==99 or i==len(rows)-1:page.save(base/'previews'/('review%d.jpg'%(i//100)),quality=88)
(base/'review.json').write_text(json.dumps([a['id'] for a in rows]),'utf8')
