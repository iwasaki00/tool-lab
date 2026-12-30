using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Globalization;

static class FlowerTrial {
    static double Y(Color c){return .2126*c.R+.7152*c.G+.0722*c.B;}
    // Population moments in non-overlapping windows, L=255.
    public static double Similarity(Bitmap a,Bitmap b){
        double sum=0;int n=0;
        for(int y=0;y<a.Height;y+=8)for(int x=0;x<a.Width;x+=8){
            double ma=0,mb=0,aa=0,bb=0,ab=0;
            for(int j=0;j<8;j++)for(int i=0;i<8;i++){
                double p=Y(a.GetPixel(x+i,y+j)),q=Y(b.GetPixel(x+i,y+j));
                ma+=p/64;mb+=q/64;aa+=p*p/64;bb+=q*q/64;ab+=p*q/64;
            }
            sum+=(2*ma*mb+6.5025)*(2*(ab-ma*mb)+58.5225)/((ma*ma+mb*mb+6.5025)*(aa+bb-ma*ma-mb*mb+58.5225));n++;
        }
        return sum/n;
    }
    public static double Texture(Bitmap b){
        double sum=0;
        for(int y=0;y<b.Height;y+=3)for(int x=0;x+2<b.Width;x+=3)
            sum+=Math.Abs(Y(b.GetPixel(x,y))-Y(b.GetPixel(x+2,y)));
        return sum*9/(b.Width*b.Height);
    }
    public static int Near(LayoutData m){
        int total=0;
        foreach(var c in m.Cells)for(int y=Math.Max(0,c.Row-1);y<=c.Row;y++)
            for(int x=Math.Max(0,c.Column-1);x<=Math.Min(m.Columns-1,c.Column+1);x++){
                if(y==c.Row&&x>=c.Column)continue;
                if(m.Cells[y*m.Columns+x].MaterialId==c.MaterialId)total++;
            }
        return total;
    }
    public static int Run(string root,string dir){
        if(Directory.Exists(dir))return 2;
        Directory.CreateDirectory(dir);
        try{
            Images.Cache=Path.Combine(Path.GetDirectoryName(root),"analysis");
            var lines=File.ReadAllLines(Path.Combine(root,"LICENSE.txt"));
            var groups=new[]{"daisy","dandelion","roses","sunflowers","tulips"}.Select(prefix=>lines.Where(l=>l.StartsWith(prefix+"/")&&l.Contains(" CC-BY by ")&&l.Contains("https://www.flickr.com/photos/")).ToArray()).ToArray();
            string target=groups[3][220];
            var selected=Enumerable.Range(0,1000).Select(i=>groups[i%5][i/5]).ToArray();
            File.WriteAllLines(Path.Combine(dir,"CREDITS.txt"),lines.Take(3).Concat(new[]{
                "Source https://storage.googleapis.com/download.tensorflow.org/example_images/flower_photos.tgz",
                "Modifications: resize, crop, mosaic arrangement, tint and JPEG encoding. Target:",target,"Materials in selection order:"}).Concat(selected));
            var o=new Settings();bool hit;var ct=CancellationToken.None;
            Func<string,Photo> read=line=>Images.Analyze(Path.Combine(root,line.Split(' ')[0]),o,ct,out hit);
            var goal=read(target);var bank=new List<Photo>();
            var csv=Path.Combine(dir,"quality.csv");
            File.WriteAllText(csv,"bank,percent,rmse,ssim,texture,retained,used,peakCount,nearPairs,ms,peakMiB\n");
            using(var reference=Images.Load(goal,160,120,o,true,ct))
            using(var sheet=new Bitmap(5*288,3*216+144))
            using(var g=Graphics.FromImage(sheet)){
                using(var thumb=Images.Load(goal,480,360,o,true,ct))thumb.Save(Path.Combine(dir,"target.jpg"),ImageFormat.Jpeg);
                int row=0;
                foreach(int count in new[]{100,500,1000}){
                    while(bank.Count<count)bank.Add(read(selected[bank.Count]));
                    if(bank.Select(p=>p.Id).Distinct().Count()!=count||bank.Any(p=>p.Id==goal.Id))throw new Exception("duplicate");
                    double initial=0;
                    for(int col=0;col<5;col++){
                        o.Tint=col*25;
                        using(var r=Engine.Make(goal,bank,o,"test",ct,v=>{}))
                        using(var actual=Images.Scale(r.Canvas,160,120,o,true)){
                            double detail=Texture(r.Canvas);
                            if(col==0)initial=detail;
                            int peak=r.Map.Cells.GroupBy(c=>c.MaterialId).Max(a=>a.Count());
                            File.AppendAllText(csv,string.Format(CultureInfo.InvariantCulture,"{0},{1},{2:F4},{3:F5},{4:F4},{5:F4},{6},{7},{8},{9},{10:F1}\n",
                                count,o.Tint,r.Error,Similarity(reference,actual),detail,detail/initial,r.Used,peak,Near(r.Map),r.Milliseconds,Process.GetCurrentProcess().PeakWorkingSet64/1048576d));
                            r.Canvas.Save(Path.Combine(dir,count+"-"+o.Tint+".jpg"),ImageFormat.Jpeg);
                            using(var small=Images.Scale(r.Canvas,288,216,o,true))g.DrawImageUnscaled(small,col*288,row*216);
                            if(count==1000)g.DrawImage(r.Canvas,new Rectangle(col*288,648,288,144),new Rectangle(816,624,288,144),GraphicsUnit.Pixel);
                        }
                    }
                    row++;
                }
                sheet.Save(Path.Combine(dir,"compare.png"),ImageFormat.Png);
            }
            return 0;
        }catch(Exception e){File.WriteAllText(Path.Combine(dir,"error.txt"),e.ToString());return 1;}
    }
}
