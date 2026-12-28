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

class ExportLog {public string World;public Dictionary<string,string[]> Files;}
static class ArtIndex {
    static byte[] Hash(byte[] b){using(var h=System.Security.Cryptography.SHA256.Create())return h.ComputeHash(b);}
    public static bool Prepare(IList<Photo> p,int[] ids,Action build){
        if(p.Count==0||p[0].IndexRoot==null){build();return false;}
        string dir=Path.Combine(p[0].IndexRoot,"index6");
        try{
            Directory.CreateDirectory(dir);
            string key=BitConverter.ToString(Hash(Encoding.UTF8.GetBytes("KD6.1-analysis5.1-"+string.Join("|",p.Select(q=>q.Id+":"+q.Average))))).Replace("-","");
            string f=Path.Combine(dir,key+".kd");
            int size=ids.Length*4;
            if(File.Exists(f)&&new FileInfo(f).Length==size+32){
                byte[] a=File.ReadAllBytes(f);
                if(Hash(a.Take(size).Concat(Encoding.ASCII.GetBytes(key)).ToArray()).SequenceEqual(a.Skip(size))){
                    Buffer.BlockCopy(a,0,ids,0,size);return true;
                }
            }
            build();var bytes=new byte[size];Buffer.BlockCopy(ids,0,bytes,0,size);
            string tmp=f+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllBytes(tmp,bytes.Concat(Hash(bytes.Concat(Encoding.ASCII.GetBytes(key)).ToArray())).ToArray());
            if(File.Exists(f))File.Replace(tmp,f,null);else File.Move(tmp,f);
        }catch(IOException){build();}catch(UnauthorizedAccessException){build();}
        return false;
    }
}
static class ArtColor {
    static double Lin(double v){v/=255;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
    static double Gamma(double v){return 255*(v<=.0031308?12.92*v:1.055*Math.Pow(v,1/2.4)-.055);}
    static double Lab(double v){return v>.008856?Math.Pow(v,1d/3):7.787*v+16d/116;}
    static double XYZ(double v){return v>.206897?v*v*v:(v-16d/116)/7.787;}
    static double[] Axes(Color c){
        double r=Lin(c.R),g=Lin(c.G),b=Lin(c.B);
        double y=Lab(.2126*r+.7152*g+.0722*b);
        return new[]{y,Lab((.4124*r+.3576*g+.1805*b)/.95047)-y,y-Lab((.0193*r+.1192*g+.9505*b)/1.08883)};
    }
    static double[] Target(Color a,Color b,Settings o,int mode){
        double l=o.Light*.01,s=o.Sat*.01,h=o.Hue*.01;
        if(mode==1){
            double hue=a.GetHue()+h*((b.GetHue()-a.GetHue()+540)%360-180);
            double sat=a.GetSaturation()*(1-s)+b.GetSaturation()*s,light=a.GetBrightness()*(1-l)+b.GetBrightness()*l;
            Func<double,double> ch=n=>{double k=(n+hue/30+12)%12;return 255*(light-sat*Math.Min(light,1-light)*Math.Max(-1,Math.Min(1,Math.Min(k-3,9-k))));};
            return new[]{ch(0),ch(8),ch(4)};
        }
        if(mode==2){
            var u=Axes(a);var v=Axes(b);double y=u[0]*(1-l)+v[0]*l;
            double x=.95047*XYZ(y+u[1]*(1-h)+v[1]*h),z=1.08883*XYZ(y-u[2]*(1-s)-v[2]*s);y=XYZ(y);
            return new[]{Gamma(3.2406*x-1.5372*y-.4986*z),Gamma(-.9689*x+1.8758*y+.0415*z),Gamma(.0557*x-.204*y+1.057*z)};
        }
        double dy=.2126*(b.R-a.R)+.7152*(b.G-a.G)+.0722*(b.B-a.B);
        return new[]{a.R+dy*l+(b.R-a.R-dy)*s,a.G+dy*l+(b.G-a.G-dy)*h,a.B+dy*l+(b.B-a.B-dy)*s};
    }
    public static Bitmap Tile(Bitmap src,Cell c,Settings o){
        var result=new Bitmap(src.Width,src.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(result)){
            double t=c.TintPercent*.01;
            if(c.Effect==0||t==0){
                g.DrawImageUnscaled(src,0,0);
                if(t>0)using(var brush=new SolidBrush(Color.FromArgb(c.TintPercent*255/100,Color.FromArgb(c.TintRGB))))g.FillRectangle(brush,0,0,src.Width,src.Height);
            }else{
                Color a;
                using(var small=Images.Scale(src,4,4,o,true))a=Color.FromArgb(Images.Reduce(Images.Sample(small,0,0,4),4,1)[0]);
                var target=Target(a,Color.FromArgb(c.TintRGB),o,c.Effect);
                if(o.Protect&&a.R>a.G&&a.G>a.B&&a.R-a.B>25&&a.GetHue()<45)t*=.75;
                double gain=1-t*(1-(o.Texture+o.Edges)/200d)*(c.Effect==3?.3:c.Effect==5?.48:.85);
                var mat=new ColorMatrix();var orig=new[]{a.R,a.G,a.B};
                for(int j=0;j<3;j++){
                    mat[j,j]=(float)gain;
                    double offset=(target[j]-orig[j])*t;
                    if(o.Protect)offset=Math.Tanh(offset/52)*52;
                    if(c.Effect==5)offset*=1-.35*Math.Abs(orig[j]-128)/128d;
                    mat[4,j]=(float)((orig[j]*(1-gain)+offset)/255);
                }
                using(var attr=new ImageAttributes()){
                    attr.SetColorMatrix(mat);
                    g.DrawImage(src,new Rectangle(0,0,src.Width,src.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel,attr);
                }
            }
        }
        return result;
    }
    public static Bitmap Get(Photo p,Bitmap src,Cell c,Settings o,int px,CancellationToken ct){
        if(c.Crop.SequenceEqual(p.Crop))return Tile(src,c,o);
        using(var f=File.OpenRead(p.Path)){
            if(Images.Digest(f,ct)!=p.Id)throw new IOException("素材の内容が変更されています。");
            using(var im=Images.Decode(f,new Photo()))
            using(var crop=new Bitmap(px,px)){
                using(var g=Graphics.FromImage(crop)){
                    g.Clear(Color.FromArgb(o.Background));var d=c.Crop;
                    g.DrawImage(im,new Rectangle(0,0,px,px),(float)(im.Width*d[0]),(float)(im.Height*d[1]),(float)(im.Width*d[2]),(float)(im.Height*d[3]),GraphicsUnit.Pixel);
                }
                return Tile(crop,c,o);
            }
        }
    }
    public static void Bake(Hybrid detail,Photo p,Cell c,Settings o,string dir,CancellationToken ct){
        if(c.Effect==0&&c.Crop.SequenceEqual(p.Crop))return;
        c.DetailId=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
        string key=c.DetailId+Hybrid.Key(p,o).Substring(64);
        int px=Math.Min(512,Math.Min(p.Width,p.Height));string name=key+"-"+px+".jpg";
        using(var src=Images.Load(p,px,px,o,false,ct))
        using(var image=Get(p,src,c,o,px,ct))Disk.Write(Path.Combine(dir,name),s=>image.Save(s,ImageFormat.Jpeg),ct);
        detail.levels[key]=new List<Level>{new Level{px=px,src=name}};
    }
}
