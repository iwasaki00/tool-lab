using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

public class Settings {
    public int Columns=40, Rows=30, Pixels=48, Tint=25, Limit=0, Distance=1, Seed=42, Mode=4, Background=-1;
    public bool Fit=false,Strict=false,AutoTint=false,Reselect=true;
    public string Policy="QUALITY";
    public bool Dynamic,Protect=true;
    public int Correction,Diversity=50,Light=90,Sat=65,Hue=50,Texture=75,Edges=70,Fidelity=80,FamilyLimit;
    public int Candidates=0,MaxTint=50;
    public long Memory { get { return 12L*Columns*Rows*Pixels*Pixels + 4096L*Columns*Rows + 128L*1048576; } }
    public void Validate(){
        if(Columns<1||Rows<1||Columns>400||Rows>400||Pixels<8||Pixels>512||
           Tint<0||Tint>100||Limit<0||Limit>160000||Distance<0||Distance>20||Seed<0||
           (Mode!=1&&Mode!=2&&Mode!=4)) throw new Exception("設定値が範囲外です。");
    }
}
public class Project {
    public string Version="0.1.0", WorkId=Guid.NewGuid().ToString("N"), Target;
    public string[] Files;
    public Settings Options=new Settings();
}
public class Photo {
    public string Id, Path, Format, Hash, Modified, Thumb;
    public int Width, Height, Orientation, Average;
    public long Bytes,ThumbBytes;
    public double Brightness;
    public int[] Quad, Detail,Histogram;
    [ScriptIgnore] public string IndexRoot;
    public string PixelHash,Family;
    public ulong DHash,PHash;
    public double Contrast,Edge;
    public int Past;
    public bool Priority;
    public double[] Crop;
    public int[] Features(int n){return n==4?Detail:n==2?Quad:new[]{Average};}
    public Size Oriented(){return Orientation>=5?new Size(Height,Width):new Size(Width,Height);}
}
public class Cell {
    public bool Locked;
    public int Weight=1,Effect;
    public string DetailId;
    public Cell Copy(){return (Cell)MemberwiseClone();}
    public int Row, Column, TintPercent, TintRGB;
    public string MaterialId, NextWorkId;
    public double X,Y,Width,Height;
    public double[] Crop;
}
public class LayoutData {
    public string SchemaVersion="1.0", WorkId, TargetId, CropMode;
    public int BackgroundRGB, Columns, Rows, TilePixels, Method, Seed;
    public List<Cell> Cells=new List<Cell>();
}
public static class Disk {
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=200000000};}
    public static T Read<T>(string file){return Json().Deserialize<T>(File.ReadAllText(file));}
    public static void Write(string path,Action<Stream> save,CancellationToken token){
        string temp=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)),Guid.NewGuid()+".part");
        using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            try {save(stream);}
            catch {stream.Dispose(); File.Delete(temp); throw;}
        }
        try {token.ThrowIfCancellationRequested(); File.Move(temp,path);}
        finally {if(File.Exists(temp))File.Delete(temp);}
    }
    public static void Save(string path,object value,CancellationToken token){
        Write(path,s=>{var data=System.Text.Encoding.UTF8.GetBytes(Json().Serialize(value));s.Write(data,0,data.Length);},token);
    }
}
public static class Images {
    public static string Cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhotoMosaicLab","cache-v1");
    public static string Digest(Stream s,CancellationToken ct){
        using(var sha=SHA256.Create()){
            byte[] b=new byte[65536];int n;
            while((n=s.Read(b,0,b.Length))>0){ct.ThrowIfCancellationRequested();sha.TransformBlock(b,0,n,b,0);}
            sha.TransformFinalBlock(b,0,0);
            s.Position=0;return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
        }
    }
    public static Image Decode(Stream s,Photo p){
        if(s.Length>512L*1024*1024)throw new InvalidDataException("512 MiB を超える画像");
        var header=new byte[32];int length=s.Read(header,0,header.Length);s.Position=0;
        string magic=BitConverter.ToString(header);
        var type=ExtraCodecs.Sniff(header);if(type!=null)return ExtraCodecs.Open(s,p,type);
        if(length<8||!new[]{"FF-D8-FF","89-50-4E-47","42-4D","47-49-46-38","49-49-2A-00","4D-4D-00-2A","00-00-01-00"}.Any(magic.StartsWith))
            throw new InvalidDataException("未対応の画像形式または画像以外のファイルです。");
        Image im=Image.FromStream(s,false,false);
        try{
            Guid f=im.RawFormat.Guid;
            p.Format=f==ImageFormat.Jpeg.Guid?"JPEG":f==ImageFormat.Png.Guid?"PNG":f==ImageFormat.Bmp.Guid?"BMP":
                f==ImageFormat.Gif.Guid?"GIF":f==ImageFormat.Tiff.Guid?"TIFF":f==ImageFormat.Icon.Guid?"ICO":null;
            if(p.Format==null)throw new Exception("未対応形式");
            if(p.Format=="TIFF")im.SelectActiveFrame(FrameDimension.Page,0);
            p.Width=im.Width;p.Height=im.Height;
            if((long)p.Width*p.Height>80000000)throw new Exception("8000万画素を超える画像");
            p.Orientation=1;
            if(im.PropertyIdList.Contains(274)){
                int o=BitConverter.ToUInt16(im.GetPropertyItem(274).Value,0);
                if(o>=1&&o<=8)p.Orientation=o;
            }
            int[] rotations={0,0,4,2,6,5,1,7,3};
            if(p.Orientation!=1)im.RotateFlip((RotateFlipType)rotations[p.Orientation]);
            return im;
        }catch{im.Dispose();throw;}
    }
    public static Bitmap Scale(Image im,int w,int h,Settings opt,bool target){
        Bitmap b=new Bitmap(w,h,PixelFormat.Format24bppRgb);
        try{
            using(var g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(opt.Background));
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                double k=opt.Fit?Math.Min((double)w/im.Width,(double)h/im.Height):Math.Max((double)w/im.Width,(double)h/im.Height);
                int dw=target?w:Math.Max(1,(int)Math.Round(k*im.Width)),dh=target?h:Math.Max(1,(int)Math.Round(k*im.Height));
                using(var attr=new ImageAttributes()){
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(im,new Rectangle((w-dw)/2,(h-dh)/2,dw,dh),0,0,im.Width,im.Height,GraphicsUnit.Pixel,attr);
                }
            }
            return b;
        }catch{b.Dispose();throw;}
    }
    public static int[] Reduce(int[] src,int side,int n){
        int[] dst=new int[n*n];int step=side/n;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int r=0,g=0,b=0;
            for(int j=0;j<step;j++)for(int i=0;i<step;i++){
                int c=src[(y*step+j)*side+x*step+i];r+=c>>16&255;g+=c>>8&255;b+=c&255;
            }
            int d=step*step;dst[y*n+x]=(r/d<<16)|(g/d<<8)|b/d;
        }
        return dst;
    }
    public static int[] Sample(Bitmap b,int x,int y,int size){
        int[] a=new int[size*size];
        for(int j=0;j<size;j++)for(int i=0;i<size;i++)a[j*size+i]=b.GetPixel(x+i,y+j).ToArgb()&0xffffff;
        return a;
    }
    public static Photo Analyze(string file,Settings opt,CancellationToken ct,out bool hit,string bank=null,bool rebuild=false){
        hit=false;file=Path.GetFullPath(file);
        using(var s=File.OpenRead(file)){
            if(s.Length>512L*1024*1024)throw new InvalidDataException("512 MiB を超える画像");
            string hash=Digest(s,ct);
            Directory.CreateDirectory(bank??Cache);
            int marker=s.ReadByte();s.Position=0;
            string frameKey=(marker==71||marker==73||marker==77)?"_first51":"";
            string key=Path.Combine(bank??Cache,hash+frameKey+"_"+opt.Background+"_"+opt.Fit+(rebuild?"_"+Guid.NewGuid().ToString("N"):""));
            // Rebuilt bank thumbnails are addressed by the stored path, not by this filename.
            // Keep the GIF/TIFF first-frame marker used by incremental scans.
            if(bank!=null&&rebuild)key=Path.Combine(bank,Guid.NewGuid().ToString("N")+frameKey);
            string meta=key+".json",thumb=key+".png";
            Photo p=null;
            if(bank==null&&File.Exists(meta)&&File.Exists(thumb)){
                try{
                    p=Disk.Read<Photo>(meta);
                    using(var check=new Bitmap(thumb))if(check.Width!=128||check.Height!=128||p.Id!=hash||p.Hash!=hash||p.Detail.Length!=16||p.Quad.Length!=4)throw new Exception();
                    hit=true;
                }catch{
                    p=null;
                    string fallback=key+"_"+Guid.NewGuid().ToString("N");
                    meta=fallback+".json";thumb=fallback+".png";
                }
            }
            if(!hit){
                p=new Photo{Id=hash,Hash=hash};
                using(var im=Decode(s,p))
                using(var small=Scale(im,128,128,opt,false)){
                    double k=Math.Min(im.Width,im.Height),w=opt.Fit?1:k/im.Width,h=opt.Fit?1:k/im.Height;
                    p.Crop=new[]{(1-w)/2,(1-h)/2,w,h};
                    using(var sample=Scale(small,32,32,opt,true)){
                        var rgb=Sample(sample,0,0,32);
                        p.Detail=Reduce(rgb,32,4);p.Quad=Reduce(rgb,32,2);p.Average=Reduce(rgb,32,1)[0];
                        p.Brightness=.2126*(p.Average>>16)+.7152*(p.Average>>8&255)+.0722*(p.Average&255);
                        if(bank!=null)PhotoBank.Describe(p,im,rgb,ct);
                    }
                    try{
                        if(!File.Exists(thumb))Disk.Write(thumb,t=>small.Save(t,ImageFormat.Png),ct);
                        if(bank==null&&!File.Exists(meta))Disk.Save(meta,p,ct);
                    }catch(IOException){if(!File.Exists(thumb))throw;}
                }
            }
            p.Path=file;p.Thumb=thumb;p.ThumbBytes=new FileInfo(thumb).Length;p.Bytes=s.Length;p.Modified=File.GetLastWriteTimeUtc(file).ToString("o");
            return p;
        }
    }
    public static Bitmap Load(Photo p,int w,int h,Settings opt,bool target,CancellationToken ct){
        if(!target&&w<=128){
            using(var b=new Bitmap(p.Thumb))return Scale(b,w,h,opt,true);
        }
        using(var s=File.OpenRead(p.Path)){
            if(Digest(s,ct)!=p.Id)throw new Exception("元画像が変更されています。再登録してください。 "+p.Path);
            using(var im=Decode(s,new Photo()))return Scale(im,w,h,opt,target);
        }
    }
}
