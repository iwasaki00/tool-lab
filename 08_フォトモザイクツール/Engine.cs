using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Diagnostics;

public class Result:IDisposable {
    public LayoutData Map;
    public Bitmap Canvas;
    public long Milliseconds;
    public double SearchMs;
    public Dictionary<int,int> Distribution;
    public double Reuse,Error;
    public int Used, Relaxed;
    public void Dispose(){if(Canvas!=null)Canvas.Dispose();}
    public string Report(){
        return string.Format("{0}   {1:N0} ms    RGB RMSE {2:F2}    使用 {3} 種    再利用 {4:P1}    近接緩和 {5}",
            Map.Method==1?"A":("B "+Map.Method+"×"+Map.Method),Milliseconds,Error,Used,Reuse,Relaxed);
    }
}
public static class Engine {
    public static string Warning(Settings o,int count){
        o.Validate();
        if(count==0)return "素材を登録してください。";
        if(o.Policy=="UNIQUE"&&count<o.Columns*o.Rows)return "UNIQUE は素材が "+(o.Columns*o.Rows-count)+" 枚不足しています。";
        if(o.Limit>0&&(long)count*o.Limit<o.Columns*o.Rows)return "使用上限では全マスに配置できません。上限を増やしてください。";
        if(o.Memory>3072L*1048576||o.Columns*o.Pixels>30000||o.Rows*o.Pixels>30000)
            return "安全上限（推定3 GiB、各辺30,000 px）を超えます。分割数またはタイル解像度を下げてください。";
        return null;
    }
    internal static int Difference(int a,int b){
        int r=(a>>16)-(b>>16),g=(a>>8&255)-(b>>8&255),d=(a&255)-(b&255);
        return r*r+g*g+d*d;
    }
    internal static bool Near(int[] grid,int x,int y,int cols,int radius,int index){
        for(int j=Math.Max(0,y-radius);j<=y;j++)
            for(int i=Math.Max(0,x-radius);i<=Math.Min(j==y?x-1:cols-1,x+radius);i++)
                if(grid[j*cols+i]==index)return true;
        return false;
    }
    public static Result Make(Photo target,IList<Photo> photos,Settings o,string work,CancellationToken ct,Action<int> progress){
        var sw=Stopwatch.StartNew();
        string warning=Warning(o,photos.Count);if(warning!=null)throw new Exception(warning);
        int cols=o.Columns,rows=o.Rows,n=cols*rows,px=o.Pixels,m=o.Mode;
        var map=new LayoutData{WorkId=work,TargetId=target.Id,Columns=cols,Rows=rows,TilePixels=px,Seed=o.Seed,
            Method=m,CropMode=o.Fit?"contain":"cover",BackgroundRGB=o.Background&0xffffff};
        Result result=new Result{Map=map};
        var timer=Stopwatch.StartNew();var index=new PhotoSearch(photos,o);timer.Stop();
        int[] counts=new int[photos.Count],grid=new int[n];
        Random rng=new Random(o.Seed);
        var tiles=new Dictionary<int,Bitmap>();
        var queue=new Queue<int>();
        int capacity=Math.Min(512,67108864/(px*px*4));
        try{
            ct.ThrowIfCancellationRequested();
            using(var refImage=Images.Load(target,cols*4,rows*4,o,true,ct)){
                result.Canvas=new Bitmap(cols*px,rows*px,PixelFormat.Format24bppRgb);
                using(var g=Graphics.FromImage(result.Canvas)){
                    for(int k=0;k<n;k++){
                        ct.ThrowIfCancellationRequested();
                        int x=k%cols,y=k/cols;
                        var full=Images.Sample(refImage,x*4,y*4,4);
                        var goal=m==4?full:Images.Reduce(full,4,m);
                        int mean=Images.Reduce(full,4,1)[0],best=-1;
                        for(int pass=0;pass<2&&best<0;pass++){
                            timer.Start();
                            best=index.Pick(goal,mean,counts,grid,x,y,rng.Next(photos.Count),pass==1);
                            timer.Stop();
                            if(pass==1){if(o.Strict)throw new Exception("近接条件を満たせません。素材を追加してください。");result.Relaxed++;}
                        }
                        if(best<0)throw new Exception("配置できる素材がありません。");
                        grid[k]=best;counts[best]++;
                        Photo photo=photos[best];int tint=index.Tint(photo,mean);
                        map.Cells.Add(new Cell{Column=x,Row=y,X=(double)x/cols,Y=(double)y/rows,Width=1.0/cols,Height=1.0/rows,
                            Effect=o.Correction,MaterialId=photo.Id,Crop=photo.Crop,TintPercent=tint,TintRGB=mean});
                        Bitmap tile;
                        if(!tiles.TryGetValue(best,out tile)){
                            if(tiles.Count>=capacity){int old=queue.Dequeue();tiles[old].Dispose();tiles.Remove(old);}
                            tile=Images.Load(photo,px,px,o,false,ct);
                            tiles.Add(best,tile);queue.Enqueue(best);
                        }
                        if(o.Correction>0){using(var art=ArtColor.Tile(tile,map.Cells[k],o))g.DrawImageUnscaled(art,x*px,y*px);}
                        else g.DrawImageUnscaled(tile,x*px,y*px);
                        if(o.Correction==0&&tint>0)using(var brush=new SolidBrush(Color.FromArgb(tint*255/100,Color.FromArgb(mean))))
                            g.FillRectangle(brush,x*px,y*px,px,px);
                        if(k%Math.Max(1,n/100)==0)progress(k*100/n);
                    }
                }
                double sumSquared=0;
                using(var actual=Images.Scale(result.Canvas,cols*4,rows*4,o,true)){
                    for(int y=0;y<rows*4;y++){
                        ct.ThrowIfCancellationRequested();
                        for(int x=0;x<cols*4;x++)sumSquared+=Difference(refImage.GetPixel(x,y).ToArgb()&0xffffff,actual.GetPixel(x,y).ToArgb()&0xffffff);
                    }
                }
                result.Error=Math.Sqrt(sumSquared/(48*n));result.Used=counts.Count(c=>c>0);
                result.Reuse=1-result.Used/(double)n;
                result.Distribution=index.Distribution;result.SearchMs=timer.Elapsed.TotalMilliseconds;result.Milliseconds=sw.ElapsedMilliseconds;progress(100);
                return result;
            }
        }catch{result.Dispose();throw;}
        finally{foreach(var tile in tiles.Values)tile.Dispose();}
    }
}
