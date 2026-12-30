using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// A single viewport buffer. All source images are opaque (transparency is flattened at import).
sealed class LiveRaster:IDisposable {
    public Bitmap Canvas;
    BitmapData output;
    int[] offset=new int[0],weight=new int[0];
    public void Start(Size size,Color background){
        if(Canvas==null||Canvas.Size!=size){
            Dispose();Canvas=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb);
            offset=new int[size.Width];weight=new int[size.Width];
        }
        using(var g=Graphics.FromImage(Canvas))g.Clear(background);
        output=Canvas.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.ReadWrite,Canvas.PixelFormat);
    }
    public void End(){Canvas.UnlockBits(output);output=null;}
    public void Dispose(){if(Canvas!=null)Canvas.Dispose();Canvas=null;}
    static uint Blend(uint a,uint b,uint t){
        const uint mask=0xff00ff;
        uint rb=(((a&mask)*(256-t)+(b&mask)*t)>>8)&mask;
        return rb|((((a&65280)*(256-t)+(b&65280)*t)>>8)&65280);
    }
    public unsafe void Paint(Bitmap image,RectangleF rect,float alpha,RectangleF clip,int color=0,int tint=0){
        if(alpha<=0||rect.Width<=0||rect.Height<=0)return;
        var bounds=Rectangle.Intersect(new Rectangle(0,0,output.Width,output.Height),Rectangle.Round(RectangleF.Intersect(rect,clip)));
        if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0)return;
        var src=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            double dx=src.Width/rect.Width,dy=src.Height/rect.Height;
            uint mix=(uint)(alpha*256);
            for(int x=bounds.Left;x<bounds.Right;x++){
                double sx=Math.Max(0,Math.Min(src.Width-1,(x+.5-rect.Left)*dx-.5));
                offset[x]=(int)sx;weight[x]=(int)((sx-offset[x])*256);
            }
            int right=bounds.Right,last=src.Width-1;
            for(int y=bounds.Top;y<bounds.Bottom;y++){
                double sy=Math.Max(0,Math.Min(src.Height-1,(y+.5-rect.Top)*dy-.5));
                int iy=(int)sy;uint fy=(uint)((sy-iy)*256);
                uint* line=(uint*)((byte*)output.Scan0+y*output.Stride);
                uint* top=(uint*)((byte*)src.Scan0+iy*src.Stride);
                uint* bottom=iy==src.Height-1?top:(uint*)((byte*)top+src.Stride);
                for(int x=bounds.Left;x<right;x++){
                    int l=offset[x],r=l<last?l+1:l;
                    uint fx=(uint)weight[x];
                    uint pixel=Blend(Blend(top[l],top[r],fx),Blend(bottom[l],bottom[r],fx),fy);
                    if(tint!=0)pixel=Blend(pixel,(uint)color,(uint)tint);
                    line[x]=mix==256?pixel:Blend(line[x],pixel,mix);
                }
            }
        }finally{image.UnlockBits(src);}
    }
}