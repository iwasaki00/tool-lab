using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;


class Pyramid7 {
    public class Block { public int x,y;public string file,sha; }
    public class Level {public int level,width,height;public List<Block> blocks=new List<Block>();}
    public string version="7.0",work,revision;public int size;public List<Level> levels=new List<Level>();
    public static long Estimate(int width,int height){return checked((long)width*height*4);}
    public static string Hash(string f){using(var s=File.OpenRead(f))return Images.Digest(s,CancellationToken.None);}
    internal static void Paint(Bitmap block,int ox,int oy,Level level,LayoutData layout,Settings opt,Dictionary<string,Photo> pool,CancellationToken ct){
        int cols=layout.Columns,rows=layout.Rows;double dx=(double)level.width/cols,dy=(double)level.height/rows;
        using(var g=Graphics.FromImage(block)){
            g.Clear(Color.FromArgb(opt.Background));g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            using(var wrap=new ImageAttributes()){
                wrap.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                for(int j=Math.Max(0,(int)(oy/dy)-1);j<rows&&j*dy<oy+block.Height+1;j++)
                for(int i=Math.Max(0,(int)(ox/dx)-1);i<cols&&i*dx<ox+block.Width+1;i++){
                    int l=(int)Math.Round(i*dx)-ox,t=(int)Math.Round(j*dy)-oy,r=(int)Math.Round((i+1)*dx)-ox,b=(int)Math.Round((j+1)*dy)-oy;
                    if(l>=block.Width||t>=block.Height||r<=0||b<=0||l==r||t==b)continue;
                    var c=layout.Cells[j*cols+i];var p=pool[c.MaterialId];
                    int px=Math.Max(8,Math.Min(Math.Min(2048,Math.Max(p.Width,p.Height)),Math.Max(r-l,b-t)));
                    using(var src=Images.Load(p,px,px,opt,false,ct))
                    using(var tile=ArtColor.Get(p,src,c,opt,px,ct))g.DrawImage(tile,new Rectangle(l,t,r-l,b-t),0,0,px,px,GraphicsUnit.Pixel,wrap);
                }
            }
        }
    }
    public static Pyramid7 Write(Shelf shelf,Work w,int width,int height,int side,string dir,CancellationToken ct,Action<string,int> progress){
        if(width<64||height<64||width>32000||height>32000||!new[]{128,256,512}.Contains(side))throw new ArgumentException("各辺 64～32000 px、タイル 128 / 256 / 512");
        Guid valid;
        if(!Guid.TryParseExact(w.Id,"N",out valid)||!Guid.TryParseExact(w.Revision,"N",out valid))throw new IOException("作品 ID または版が不正です。");
        var data=new Pyramid7{work=w.Id,revision=w.Revision,size=side};
        var layout=Disk.Read<LayoutData>(shelf.FileOf(w,".json"));var opt=w.Config.Options;
        if(layout.Cells.Any(c=>!shelf.BankPool.ContainsKey(c.MaterialId)))throw new IOException("使用不能の素材があります。");
        string key=w.Id+"-"+w.Revision+"-"+width+"x"+height+"-"+side;
        dir=Path.Combine(dir,key);
        int total=0;
        while(true){
            data.levels.Insert(0,new Level{width=width,height=height});
            total+=((width+side-1)/side)*((height+side-1)/side);
            if(Math.Max(width,height)<=side)break;
            width=(width+1)/2;height=(height+1)/2;
        }
        Directory.CreateDirectory(dir);int done=0;
        string log=Path.Combine(dir,"progress.txt");
        var known=new Dictionary<string,string>();
        if(File.Exists(log))foreach(string line in File.ReadLines(log)){
            var pair=line.Split(' ');if(pair.Length==2)known[pair[0]]=pair[1];
        }
        Mega.Space(dir,Math.Max(1,total-known.Count)*(long)side*side*3);
        using(var journal=new StreamWriter(log,true,Encoding.ASCII)){
            journal.AutoFlush=true;
            foreach(var level in data.levels){
                int index=level.level=data.levels.IndexOf(level);
                for(int y=0;y<level.height;y+=side)for(int x=0;x<level.width;x+=side){
                    ct.ThrowIfCancellationRequested();
                    var tile=new Block{x=x/side,y=y/side,file="z"+index+"-"+x/side+"-"+y/side+".jpg"};
                    string file=Path.Combine(dir,tile.file);string expected;
                    if(known.TryGetValue(tile.file,out expected)&&File.Exists(file)&&Hash(file)==expected)tile.sha=expected;
                    else{
                        using(var b=new Bitmap(Math.Min(side,level.width-x),Math.Min(side,level.height-y),PixelFormat.Format24bppRgb)){
                            Paint(b,x,y,level,layout,opt,shelf.BankPool,ct);
                            if(File.Exists(file)){
                                if(!File.Exists(log)||!known.ContainsKey(tile.file))throw new IOException("未登録の同名ファイルがあります。");
                                string temp=file+"."+Guid.NewGuid().ToString("N");
                                Disk.Write(temp,s=>b.Save(s,ImageFormat.Jpeg),ct);File.Replace(temp,file,null);
                            }else Disk.Write(file,s=>b.Save(s,ImageFormat.Jpeg),ct);
                        }
                        tile.sha=Hash(file);journal.WriteLine(tile.file+" "+tile.sha);
                    }
                    level.blocks.Add(tile);done++;
                    if(done%10==0||done==total)progress("レベル "+index+"　"+done+"/"+total,done*100/total);
                }
            }
        }
        foreach(var t in data.levels.SelectMany(l=>l.blocks)){ct.ThrowIfCancellationRequested();if(Hash(Path.Combine(dir,t.file))!=t.sha)throw new IOException("タイル検証失敗");}
        string manifest=Path.Combine(dir,"pyramid.json");
        if(!File.Exists(manifest))Disk.Save(manifest,data,ct);
        else if(File.ReadAllText(manifest)!=Disk.Json().Serialize(data))throw new IOException("既存の目録と不一致です。別の出力先を指定してください。");
        var preview=Path.Combine(dir,"index.html");
        if(!File.Exists(preview))Disk.Write(preview,stream=>{
            var bytes=Encoding.UTF8.GetBytes(Template.Replace("__DATA__",Disk.Json().Serialize(data)));stream.Write(bytes,0,bytes.Length);
        },ct);
        return data;
    }
    const string Template=@"<!doctype html><html lang=ja><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>MEGA / 07</title>
<style>body{margin:0;background:#121e28;overflow:hidden;font:16px system-ui;color:white}canvas{touch-action:none}header{position:fixed;left:20px;top:16px;background:#172739dc;padding:14px;border-radius:10px}button{padding:6px;background:teal;color:white;border:none}</style>
<canvas></canvas><header>MEGA 07　<button onclick='scale(2)'>＋</button> <button onclick='scale(.5)'>－</button> <button onclick='reset()'>全体</button>　<span></span></header>
<script>
const data=__DATA__,c=document.querySelector('canvas'),ctx=c.getContext('2d'),levels=data.levels,last=levels.at(-1),cache=new Map()
let zoom,left,topY,start
function reset(){c.width=innerWidth;c.height=innerHeight;zoom=Math.min(c.width/last.width,c.height/last.height);left=(c.width-last.width*zoom)/2;topY=(c.height-last.height*zoom)/2;paint()}
function scale(f,x=c.width/2,y=c.height/2){if(f*zoom>8||f*zoom<.002)return;zoom*=f;left=x+(left-x)*f;topY=y+(topY-y)*f;paint()}
function paint(){
 ctx.clearRect(0,0,c.width,c.height)
 const level=levels.find(l=>l.width>=zoom*last.width)||last
 for(const l of [levels[0],level]){
 const s=data.size*zoom*last.width/l.width
 for(const t of l.blocks){
 let x=left+t.x*s,y=topY+t.y*s
 if(x>c.width||y>c.height||x+s<0||y+s<0)continue
 let im=cache.get(t.file)
 if(!im){im=new Image();im.onload=()=>requestAnimationFrame(paint);im.src=t.file}
 cache.delete(t.file);cache.set(t.file,im)
 if(im.naturalWidth)ctx.drawImage(im,Math.floor(x),Math.floor(y),Math.ceil(x+s*im.naturalWidth/data.size)-Math.floor(x),Math.ceil(y+s*im.naturalHeight/data.size)-Math.floor(y))
 }}
 while(cache.size>Math.max(180,Math.ceil(c.width*c.height*8/data.size/data.size)))cache.delete(cache.keys().next().value)
 document.querySelector('span').textContent='L'+level.level+'　'+level.width+' × '+level.height+'　'+(zoom*100).toFixed(1)+'%'
}
c.onwheel=e=>scale(e.deltaY<0?1.25:.8,e.clientX,e.clientY)
c.onpointerdown=e=>{c.setPointerCapture(e.pointerId);start=[e.clientX-left,e.clientY-topY]}
c.onpointermove=e=>{if(start){left=e.clientX-start[0];topY=e.clientY-start[1];paint()}}
c.onpointerup=c.onpointercancel=()=>start=null;onresize=reset;reset()
</script></html>";
}