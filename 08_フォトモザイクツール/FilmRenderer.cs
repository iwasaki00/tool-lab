using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;


class FilmRenderer:IDisposable {
    public class View {public string Id;public double X,Y,W,H,R,ClipW,ClipH;}
    public class Frame {public View A,B;public double Mix;}
    public FilmWorld World;public Movie Film;
    public int Width,Height,Hits,Decodes,High,Reads;
    public long ReadTicks,DecodeTicks;
    public double[] Stops;
    readonly Dictionary<string,Bitmap> cache=new Dictionary<string,Bitmap>();
    readonly LinkedList<string> order=new LinkedList<string>();
    readonly Bitmap canvas;
    public byte[] Buffer;
    public int PeakCache;
    long bytes;
    Pyramid7 pyramid;
    string root;
    public FilmRenderer(FilmWorld w,Movie p,int width,int height){
        World=w;Film=p;Width=width;Height=height;w.Check(p);
        canvas=new Bitmap(width,height,PixelFormat.Format32bppRgb);Buffer=new byte[width*height*4];
        double sum=0;Stops=p.Shots.Select(s=>sum+=s.Span()).ToArray();
        if(p.Pyramid!=""){
            root=Path.GetDirectoryName(Path.GetFullPath(p.Pyramid));pyramid=Disk.Read<Pyramid7>(p.Pyramid);
            if(pyramid.size!=128&&pyramid.size!=256&&pyramid.size!=512||pyramid.levels.Count==0)throw new IOException("ピラミッド形式エラー");
            foreach(var level in pyramid.levels){
                int nx=(level.width+pyramid.size-1)/pyramid.size,ny=(level.height+pyramid.size-1)/pyramid.size;
                if(level.width<1||level.height<1||level.width>32000||level.height>32000||level.blocks.Count!=nx*ny||level.blocks.Any(b=>b.x<0||b.y<0||b.x>=nx||b.y>=ny||b.sha==null||b.sha.Length!=64||b.file!="z"+level.level+"-"+b.x+"-"+b.y+".jpg")||level.blocks.Select(b=>b.file).Distinct().Count()!=nx*ny)throw new IOException("分割画像の目録に欠落があります。");
            }
            if(!w.Works.ContainsKey(pyramid.work)||w.Local==null||w.Local[pyramid.work].Revision!=pyramid.revision)throw new IOException("分割画像の作品・版が一致しません。");
        }
    }
    public static double Clamp(double x){return Math.Min(1,Math.Max(0,x));}
    public static double Smooth(double x){x=Clamp(x);return x*x*(3-2*x);}
    View Base(string key,double r){
        var map=World.Map(key);double aspect=(double)map.Columns/map.Rows;
        double c=Math.Abs(Math.Cos(r)),s=Math.Abs(Math.Sin(r));
        double h=Math.Max((Width*c+Height*s)/aspect,Width*s+Height*c);
        return new View{Id=key,W=h*aspect,H=h,X=0,Y=0,R=r};
    }
    static View Fit(View v,double x,double y,double z){
        v.W*=z;v.H*=z;v.X=(.5-x)*v.W;v.Y=(.5-y)*v.H;return v;
    }
    Frame Replay(View view,int index){
        var result=new Frame{A=view};
        var keys=Film.Track;
        // The Web recording stores a link sample immediately before the id changes.
        int stop=index;
        while(stop+1<keys.Count&&keys[stop+1].id==view.Id&&keys[stop].action!="link"&&keys[stop].t-keys[index].t<4)stop++;
        var link=keys[stop];
        if(link.action!="link"||stop+1>=keys.Count||link.tile<0)return result;
        var cells=World.Map(view.Id).Cells;
        if(link.tile>=cells.Count)return result;
        var tile=cells[link.tile];var next=keys[stop+1];
        if(next.id!=tile.NextWorkId)return result;
        double z=view.W/Base(view.Id,view.R).W/link.z;
        result.Mix=Smooth((z-.19)/.77);
        var childView=Fit(Base(next.id,view.R),next.x,next.y,next.z*z);
        childView.X+=view.X+(link.x-.5)*view.W;
        childView.Y+=view.Y+(link.y-.5)*view.H;
        childView.ClipW=tile.Width*view.W;childView.ClipH=tile.Height*view.H;
        result.B=childView;return result;
    }
    public Frame At(double progress){
        var f=Film;double u=Clamp(progress);
        if(f.Loop=="往復"||f.Mode=="BOOMERANG")u=1-Math.Abs(2*u-1);
        if(f.Track.Count>0){
            double time=f.Track.Last().t*u;int lo=0,hi=f.Track.Count-1;
            while(lo<hi){int mid=(lo+hi+1)/2;if(f.Track[mid].t<=time)lo=mid;else hi=mid-1;}
            var a=f.Track[lo];var b=f.Track[Math.Min(lo+1,f.Track.Count-1)];double m=Clamp((time-a.t)/Math.Max(.00001,b.t-a.t));
            if(a.id!=b.id&&a.action=="link")return Replay(Fit(Base(a.id,a.r),a.x,a.y,a.z),lo);
            if(a.id!=b.id)return new Frame{A=Fit(Base(a.id,a.r),a.x,a.y,a.z),B=Fit(Base(b.id,b.r),b.x,b.y,b.z),Mix=m};
            return Replay(Fit(Base(a.id,a.r+(b.r-a.r)*m),a.x+(b.x-a.x)*m,a.y+(b.y-a.y)*m,a.z*Math.Pow(b.z/a.z,m)),lo);
        }
        double t=u*Stops.Last();int i=Array.BinarySearch(Stops,t);if(i<0)i=~i;i=Math.Min(Stops.Length-1,i);
        var shot=f.Shots[i];double x=Clamp((t-(i==0?0:Stops[i-1])-shot.Hold)*shot.Speed/shot.Length);
        if(shot.Reverse)x=1-x;
        double q=f.Curve=="等速"?x:f.Curve=="余韻"?x*x*x*(10+x*(-15+6*x)):Smooth(x);
        if(f.Mode=="INFINITE FLIGHT"||f.Mode=="ENDLESS")q=x*.38+q*.62;
        double pulse=Math.Pow(Math.Sin(Math.PI*q),2),angle=shot.Angle*Math.PI/180*pulse;
        var parent=Base(shot.Reverse?shot.To:shot.From,angle);
        if(shot.Tile<0)return new Frame{A=Fit(parent,.5+(shot.X-.5)*pulse,.5+(shot.Y-.5)*pulse,1+(shot.Zoom-1)*pulse)};
        var c=World.Map(parent.Id).Cells[shot.Tile];var child=Base(shot.Reverse?shot.From:shot.To,angle);
        double factor=Math.Max(child.W/(c.Width*parent.W),child.H/(c.Height*parent.H));
        double zoom=Math.Pow(factor,q)*(1+(shot.Zoom-1)*pulse);
        double pan=(1-Math.Pow(factor,-2*q))/Math.Max(.0001,1-Math.Pow(factor,-2));
        double cx=.5+(c.X+c.Width*.5-.5)*pan+(shot.X-.5)*pulse/zoom;
        double cy=.5+(c.Y+c.Height*.5-.5)*pan+(shot.Y-.5)*pulse/zoom;
        double iw=(Width*Math.Abs(Math.Cos(angle))+Height*Math.Abs(Math.Sin(angle)))/(2*parent.W*zoom);
        double ih=(Height*Math.Abs(Math.Cos(angle))+Width*Math.Abs(Math.Sin(angle)))/(2*parent.H*zoom);
        Fit(parent,Math.Min(1-iw,Math.Max(iw,cx)),Math.Min(1-ih,Math.Max(ih,cy)),zoom);
        child.X=parent.X+(c.X+c.Width*.5-.5)*parent.W;child.Y=parent.Y+(c.Y+c.Height*.5-.5)*parent.H;
        child.W*=zoom/factor;child.H*=zoom/factor;
        child.ClipW=c.Width*parent.W;child.ClipH=c.Height*parent.H;
        double cover=Math.Max(child.ClipW/child.W,child.ClipH/child.H);
        // Maintain the child's aspect ratio as the portal exceeds the viewport.
        double stretch=1+(cover-1)*(1-Smooth((q-.63)/.37));
        child.W*=stretch;child.H*=stretch;
        double fade=Math.Min(.94,Math.Max(.02,shot.Fade));
        return new Frame{A=parent,B=child,Mix=Smooth((q-1+fade)/fade)};
    }
    Bitmap Cached(string key,Func<Bitmap> create){
        Bitmap im;if(cache.TryGetValue(key,out im)){Hits++;order.Remove(key);order.AddLast(key);return im;}
        im=create();order.AddLast(key);cache.Add(key,im);bytes+=4L*im.Width*im.Height;
        while((bytes>330L*1048576||cache.Count>180)&&cache.Count>1){
            string old=order.First.Value;order.RemoveFirst();var b=cache[old];bytes-=4L*b.Width*b.Height;b.Dispose();cache.Remove(old);
        }
        PeakCache=Math.Max(PeakCache,cache.Count);return im;
    }
    Bitmap Read(string path,string sha=null){
        long now=Stopwatch.GetTimestamp();var raw=File.ReadAllBytes(path);Reads++;ReadTicks+=Stopwatch.GetTimestamp()-now;
        using(var stream=new MemoryStream(raw)){
            if(sha!=null&&Images.Digest(stream,CancellationToken.None)!=sha)throw new IOException("画像タイル破損");
            stream.Position=0;now=Stopwatch.GetTimestamp();using(var src=new Bitmap(stream)){
                var im=new Bitmap(src);Decodes++;DecodeTicks+=Stopwatch.GetTimestamp()-now;return im;
            }
        }
    }
    Bitmap Sheet(string id){
        var m=World.Map(id);
        int px=Math.Min(Math.Max(Width,Height)>2400?224:144,Math.Min(4700/Math.Max(m.Rows,m.Columns),(int)Math.Sqrt(16000000d/m.Cells.Count)));
        if(px<=m.TilePixels||World.Local==null&&World.Detail.Count==0)return Read(World.FileIn(World.Works[id].image));
        var sheet=new Bitmap(px*m.Columns,px*m.Rows,PixelFormat.Format32bppRgb);
        var opt=World.Local==null?new Settings():World.Local[id].Config.Options;
        try{
            using(var g=Graphics.FromImage(sheet)){
                g.PixelOffsetMode=PixelOffsetMode.Half;g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                using(var wrap=new ImageAttributes()){
                    wrap.SetWrapMode(WrapMode.TileFlipXY);
                    foreach(var c in m.Cells){
                        var dest=new Rectangle(px*c.Column,px*c.Row,px,px);
                        if(World.Local!=null){
                            var photo=World.Shelf.BankPool[c.MaterialId];
                            long now=Stopwatch.GetTimestamp();
                            using(var src=Images.Load(photo,px,px,opt,false,CancellationToken.None))
                            using(var tile=ArtColor.Get(photo,src,c,opt,px,CancellationToken.None)){
                                g.DrawImageUnscaled(tile,dest.Location);Decodes++;DecodeTicks+=Stopwatch.GetTimestamp()-now;
                            }
                        }else{
                            string key=(c.DetailId??c.MaterialId)+"-"+m.BackgroundRGB.ToString("X6")+"-"+(m.CropMode=="contain"?1:0);
                            Level[] levels;
                            if(!World.Detail.TryGetValue(key,out levels)){
                                var match=World.Detail.FirstOrDefault(pair=>pair.Key.StartsWith((c.DetailId??c.MaterialId)+"-"));
                                levels=match.Value;
                            }
                            if(levels==null||levels.Length==0)throw new IOException("高精細素材がありません。");
                            var level=levels.OrderBy(l=>l.px).FirstOrDefault(l=>l.px>=px)??levels.Last();
                            var src=Cached(level.src,()=>Read(World.FileIn(level.src)));
                            g.DrawImage(src,dest,0,0,src.Width,src.Height,GraphicsUnit.Pixel,wrap);
                            if(c.DetailId==null&&c.TintPercent>0)using(var brush=new SolidBrush(Color.FromArgb(c.TintPercent*255/100,Color.FromArgb(c.TintRGB))))g.FillRectangle(brush,dest);
                        }
                    }
                }
            }
            High++;return sheet;
        }catch{sheet.Dispose();throw;}
    }
    // A rotated image is sampled directly in output coordinates. The source never grows with zoom.
    unsafe void Layer(Bitmap src,View v,double mix,bool clear){
        if(src.Width<2||src.Height<2||v.W<=0||v.H<=0)throw new IOException("入力サイズが不正です。");
        var data=src.LockBits(new Rectangle(0,0,src.Width,src.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        int w=src.Width,h=src.Height,stride=data.Stride/4,alpha=(int)(mix*256+.5);
        double c=Math.Cos(v.R),s=Math.Sin(v.R),sx=w/v.W,sy=h/v.H;
        int marginX=v.ClipW<=0?0:Math.Max(0,(int)((w-v.ClipW*sx)*.5)),marginY=v.ClipH<=0?0:Math.Max(0,(int)((h-v.ClipH*sy)*.5));
        try{
            fixed(byte* ptr=Buffer){
                IntPtr dst=(IntPtr)ptr;
                Parallel.For(0,Height,new ParallelOptions{MaxDegreeOfParallelism=6},y=>{
                    uint* row=(uint*)dst+y*Width;uint* start=(uint*)data.Scan0;
                    double dy=y+.5-Height*.5,dx=.5-Width*.5;
                    long ax=(long)(((dx*c+dy*s-v.X)*sx+w*.5-.5)*1048576),ay=(long)(((-dx*s+dy*c-v.Y)*sy+h*.5-.5)*1048576);
                    long stepx=(long)Math.Round(c*sx*1048576),stepy=(long)Math.Round(-s*sy*1048576);
                    const uint mask=0x00ff00ff;
                    for(int x=0;x<Width;x++,ax+=stepx,ay+=stepy){
                        int a=(int)(ax>>20),b=(int)(ay>>20);
                        if(!clear&&(a<marginX||b<marginY||a>=w-marginX||b>=h-marginY))continue;
                        if((uint)a>=(uint)(w-1)||(uint)b>=(uint)(h-1)){
                            if(!clear&&(a< -1||b< -1||a>=w||b>=h))continue;
                            a=Math.Min(w-2,Math.Max(0,a));b=Math.Min(h-2,Math.Max(0,b));
                        }
                        uint* p=start+b*stride+a;uint fx=(uint)(ax>>12)&255,fy=(uint)(ay>>12)&255;
                        uint l=p[0],r=p[1],d=p[stride],e=p[stride+1];
                        uint top=((((l&mask)*(256-fx)+(r&mask)*fx)>>8)&mask)|((((l>>8&255)*(256-fx)+(r>>8&255)*fx))&65280);
                        uint bottom=((((d&mask)*(256-fx)+(e&mask)*fx)>>8)&mask)|((((d>>8&255)*(256-fx)+(e>>8&255)*fx))&65280);
                        uint rgb=((((top&mask)*(256-fy)+(bottom&mask)*fy)>>8)&mask)|((((top>>8&255)*(256-fy)+(bottom>>8&255)*fy))&65280);
                        if(alpha<256){
                            uint old=row[x],u=(uint)alpha;
                            rgb=((((old&mask)*(256-u)+(rgb&mask)*u)>>8)&mask)|(((old>>8&255)*(256-u)+(rgb>>8&255)*u)&65280);
                        }
                        row[x]=rgb;
                    }
                });
            }
        }finally{src.UnlockBits(data);}
    }
    void Paint(View v,double blend,bool first){
        if(blend<=0)return;
        if(pyramid!=null&&pyramid.work==v.Id){
            var l=pyramid.levels.FirstOrDefault(a=>a.width>=v.W&&a.height>=v.H)??pyramid.levels.Last();
            double extX=.5*(Math.Abs(Math.Cos(v.R))*Width+Math.Abs(Math.Sin(v.R))*Height);
            double extY=.5*(Math.Abs(Math.Sin(v.R))*Width+Math.Abs(Math.Cos(v.R))*Height);
            double left=Math.Max(0,(-extX-v.X)/v.W+.5),top=Math.Max(0,(-extY-v.Y)/v.H+.5);
            int x0=Math.Max(0,(int)(left*l.width)-2),y0=Math.Max(0,(int)(top*l.height)-2);
            int x1=Math.Min(l.width,(int)Math.Ceiling(((extX-v.X)/v.W+.5)*l.width)+2);
            int y1=Math.Min(l.height,(int)Math.Ceiling(((extY-v.Y)/v.H+.5)*l.height)+2);
            if(x1<=x0||y1<=y0)throw new IOException("カメラが画像外です。");
            double scale=Math.Min(1,5000d/Math.Max(x1-x0,y1-y0));
            using(var roi=new Bitmap(Math.Max(2,(int)((x1-x0)*scale)),Math.Max(2,(int)((y1-y0)*scale)),PixelFormat.Format32bppRgb)){
                using(var g=Graphics.FromImage(roi)){
                    g.ScaleTransform((float)roi.Width/(x1-x0),(float)roi.Height/(y1-y0));
                    foreach(var block in l.blocks){
                        int x=block.x*pyramid.size,y=block.y*pyramid.size;
                        if(x>=x1||y>=y1||x+pyramid.size<=x0||y+pyramid.size<=y0)continue;
                        if(Path.GetFileName(block.file)!=block.file)throw new IOException();
                        var tile=Cached(block.file,()=>Read(Path.Combine(root,block.file),block.sha));
                        g.DrawImage(tile,new Rectangle(x-x0,y-y0,tile.Width,tile.Height));
                    }
                }
                Layer(roi,new View{X=v.X+((x0+x1)*.5/l.width-.5)*v.W,Y=v.Y+((y0+y1)*.5/l.height-.5)*v.H,W=v.W*(x1-x0)/l.width,H=v.H*(y1-y0)/l.height,R=v.R},blend,first);
            }
        }else Layer(Cached(v.Id,()=>Sheet(v.Id)),v,blend,first);
    }
    public byte[] Draw(int index){
        var p=Film;double time=index/(double)p.Fps,u=time/p.Seconds;
        var f=At(u);
        Paint(f.A,1,true);Paint(f.B,f.Mix,false);
        if(p.Loop=="クロスフェード"&&u>.90)Paint(At(0).A,Smooth((u-.9)*10),false);
        bool intro=time<p.TextSeconds&&p.Title!="",outro=!intro&&time>p.Seconds-p.TextSeconds&&p.End!="";
        string text=intro?p.Title:outro?p.End:p.Names?World.Works[f.Mix>.5?f.B.Id:f.A.Id].name:"";
        if(text!=""){
            var data=canvas.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            Marshal.Copy(Buffer,0,data.Scan0,Buffer.Length);canvas.UnlockBits(data);
            using(var g=Graphics.FromImage(canvas))using(var font=new Font("Yu Gothic UI",(float)(Height*p.FontSize*.01),FontStyle.Bold,GraphicsUnit.Pixel)){
                var size=g.MeasureString(text,font);float x=(Width-size.Width)/2,y=(float)((Height-size.Height)*p.Position/100);
                double tt=time<p.TextSeconds&&p.Title!=""?time:p.Seconds-time;
                int a=(int)(255*(!intro&&!outro?1:Smooth(Math.Min(tt,p.TextSeconds-tt)*3)));
                using(var shadow=new SolidBrush(Color.FromArgb(a,0,0,0)))g.DrawString(text,font,shadow,x+2,y+2);
                using(var white=new SolidBrush(Color.FromArgb(a,255,255,255)))g.DrawString(text,font,white,x,y);
            }
            data=canvas.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);Marshal.Copy(data.Scan0,Buffer,0,Buffer.Length);canvas.UnlockBits(data);
        }
        return Buffer;
    }
    public Bitmap Still(int index){
        Draw(index);var b=new Bitmap(Width,Height,PixelFormat.Format32bppRgb);
        var data=b.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
        Marshal.Copy(Buffer,0,data.Scan0,Buffer.Length);b.UnlockBits(data);return b;
    }
    public void Dispose(){canvas.Dispose();foreach(var im in cache.Values)im.Dispose();}
}
