# Local file-format and scaling test vectors only. Never imported by the app.
from pathlib import Path
import sys, random, shutil
root=Path("lab/v5")
sys.path.insert(0,str(root/"fixture-tools"))
from PIL import Image, ImageDraw, ImageEnhance
import pillow_heif
pillow_heif.register_heif_opener()
rng=random.Random(371)
def color():
    return tuple(rng.randrange(256) for _ in range(3))
def pattern(w,h):
    im=Image.new("RGB",(w,h),color())
    g=ImageDraw.Draw(im)
    for _ in range(12):
        x,y=rng.randrange(w),rng.randrange(h)
        g.ellipse((x,y,x+rng.randrange(1,w//2),y+rng.randrange(1,h//2)),fill=color())
    return im
d=root/"formats"
d.mkdir(exist_ok=True)
a=pattern(320,240)
b=pattern(320,240)
for ext in ["heic","avif","webp","png","jpg","bmp","ico","gif","tiff"]:
    opts={"save_all":True,"append_images":[b]} if ext in ["gif","tiff"] else {}
    if ext=="heic":opts["format"]="HEIF"
    a.save(d/("sample."+ext),**opts)
shutil.copyfile(d/"sample.heic",d/"test.heif")
shutil.copyfile(d/"sample.webp",d/"wrong.img")
(d/"broken.jpg").write_bytes((d/"sample.jpg").read_bytes()[:17])
(d/"unknown").write_bytes(b"not an image")
d=root/"similar";d.mkdir(exist_ok=True)
a.save(d/"original.png")
shutil.copyfile(d/"original.png",d/"renamed.img")
a.save(d/"same.bmp")
a.resize((160,120)).save(d/"resize.png")
a.save(d/"loss.jpg",quality=55)
a.crop((16,12,304,228)).save(d/"crop.png")
ImageEnhance.Brightness(a).enhance(1.15).save(d/"light.png")
a.paste((230,180,35),(155,120,175,140))
a.save(d/"burst.png")
for i in range(10000):
    d=root/"scale"/("1" if i<1000 else "5" if i<5000 else "10")
    d.mkdir(parents=True,exist_ok=True)
    path=d/("%05d.jpg"%i)
    if not path.exists():pattern(96+i%3*12,96+i%5*8).save(path,quality=85)
