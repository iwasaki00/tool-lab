using System;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Threading;

static class Density {
    public static int Rows(int x,Size s,int manual){
        if(manual!=0)return manual;
        double y=Math.Round((double)x*s.Height/s.Width);
        return (int)Math.Max(1,Math.Min(1000000,y));
    }
    public static void Check(int x,int y,int count,Settings opt){
        long total=(long)x*y;
        if(x<4||x>300||y<1||y>600||total>160000)
            throw new IOException("横4～300、縦1～600、計16万タイル以内にしてください。");
        int limit=opt.Policy=="UNIQUE"?1:opt.Limit;
        if(limit>0&&(long)count*limit<total)
            throw new IOException(string.Format("配置 {0:N0} 枚に対し、素材 {1} 枚 × 上限 {2} 回です。分割数を減らすか、使用回数を {3} 回以上にしてください。",total,count,limit,(total+count-1)/count));
    }
    public static bool Single(int w,int h){return w>0&&h>0&&w<=30000&&h<=30000&&Pyramid7.Estimate(w,h)<=512L*1024*1024;}
    public static string Usage(LiveMap map,List<Photo> pool){
        var groups=map.Tiles.GroupBy(i=>i).OrderByDescending(g=>g.Count()).ToArray();
        int used=groups.Length,n=map.Tiles.Length;
        return string.Format("登録 {0:N0} 枚　配置 {1:N0} タイル\n使用 {2:N0} 種類　未使用 {3} 種類　利用率 {4:P1}\n重複 {5:N0} 枚　重複率 {6:P1}\n平均 {7:F2} 回　最大 {8} 回\n\n使用回数 上位10枚\n",pool.Count,n,used,pool.Count-used,(double)used/pool.Count,n-used,(double)(n-used)/n,(double)n/used,groups[0].Count())+
            string.Join("\n",groups.Take(10).Select(g=>g.Count()+" 回    "+Path.GetFileName(pool[g.Key].Path)));
    }
    public static void Paint(Bitmap block,int ox,int oy,LiveMap m,List<Photo> pool,Settings opt,int px,CancellationToken ct){
        var tiles=new Dictionary<int,Bitmap>();
        try{
            using(var g=Graphics.FromImage(block))
            using(var brush=new SolidBrush(Color.Black)){
                for(int y=0;y<block.Height;y+=px)for(int x=0;x<block.Width;x+=px){
                    ct.ThrowIfCancellationRequested();
                    int k=(y+oy)/px*m.X+(x+ox)/px,id=m.Tiles[k];
                    Bitmap b;
                    if(!tiles.TryGetValue(id,out b)){
                        if(tiles.Count>=512){foreach(var t in tiles.Values)t.Dispose();tiles.Clear();}
                        b=Images.Load(pool[id],px,px,opt,false,ct);tiles.Add(id,b);
                    }
                    g.DrawImageUnscaled(b,x,y);
                    brush.Color=Color.FromArgb(opt.Tint*255/100,Color.FromArgb(m.Colors[k]));
                    g.FillRectangle(brush,x,y,px,px);
                }
            }
        }finally{foreach(var b in tiles.Values)b.Dispose();}
    }
}