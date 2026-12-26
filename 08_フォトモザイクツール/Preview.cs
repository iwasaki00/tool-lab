using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class Preview:Control {
    public Bitmap Target;
    public Result Output;
    public int Mode=1,Shown=int.MaxValue;
    public float Zoom=1,Split=.5f;
    PointF pan;
    Point last,down;
    bool sliding;
    public Action<Cell> Selected;
    public Preview(){
        DoubleBuffered=true;BackColor=Color.FromArgb(23,29,39);Dock=DockStyle.Fill;
        Cursor=Cursors.Hand;
    }
    public void ResetView(){pan=PointF.Empty;Zoom=1;Split=.5f;Invalidate();}
    RectangleF BoundsForImage(){
        Image b=Output==null?Target:Output.Canvas;
        if(b==null)return RectangleF.Empty;
        float k=Math.Min(Math.Max(1,Width-48)/(float)b.Width,Math.Max(1,Height-56)/(float)b.Height)*Zoom;
        return new RectangleF((Width-b.Width*k)/2+pan.X,(Height-b.Height*k)/2+pan.Y,b.Width*k,b.Height*k);
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;var box=BoundsForImage();
        if(Target==null){
            TextRenderer.DrawText(g,"目標画像を選択してください\r\n\r\n素材はここにドロップできます",Font,ClientRectangle,Color.LightSteelBlue,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;
        }
        g.InterpolationMode=Zoom>=4?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        if(Output==null||Mode!=1||Shown<Output.Map.Cells.Count)g.DrawImage(Target,box);
        if(Output==null||Mode==0)return;
        var map=Output.Map;float cut=box.Left+box.Width*Split;
        if(Mode==2)g.SetClip(new RectangleF(cut,box.Top,box.Width*(1-Split),box.Height));
        if(Shown<map.Cells.Count){
            float h=box.Height/map.Rows;
            using(var area=new Region(new RectangleF(box.X,box.Y,box.Width,h*(Shown/map.Columns)))){
                area.Union(new RectangleF(box.X,box.Y+h*(Shown/map.Columns),box.Width*(Shown%map.Columns)/map.Columns,h));
                g.SetClip(area,CombineMode.Intersect);
            }
        }
        g.DrawImage(Output.Canvas,box);g.ResetClip();
        if(Mode==2){g.DrawLine(Pens.White,cut,box.Top,cut,box.Bottom);g.FillEllipse(Brushes.White,cut-6,box.Y+box.Height/2-6,12,12);}
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        float old=Zoom;Zoom=Math.Max(.1f,Math.Min(64,Zoom*(e.Delta>0?1.2f:1/1.2f)));
        pan.X+=(e.X-Width/2-pan.X)*(1-Zoom/old);pan.Y+=(e.Y-Height/2-pan.Y)*(1-Zoom/old);Invalidate();
    }
    public void VerifyZoom(){
        OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,Width/2,Height/2,120));
        if(Zoom<=1)throw new Exception("zoom in");
        OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,Width/2,Height/2,-120));
        if(Math.Abs(Zoom-1)>.001)throw new Exception("zoom out");
    }
    protected override void OnMouseDown(MouseEventArgs e){
        Focus();Capture=true;down=last=e.Location;var b=BoundsForImage();
        sliding=Mode==2&&Math.Abs(e.X-b.X-b.Width*Split)<12;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(!Capture||e.Button!=MouseButtons.Left)return;
        var b=BoundsForImage();
        if(sliding&&b.Width>0)Split=Math.Max(0,Math.Min(1,(e.X-b.X)/b.Width));
        else{pan.X+=e.X-last.X;pan.Y+=e.Y-last.Y;}
        last=e.Location;Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        Capture=false;var b=BoundsForImage();
        if(sliding||Mode==0||Output==null||!b.Contains(e.Location)||Math.Abs(e.X-down.X)+Math.Abs(e.Y-down.Y)>4)return;
        var m=Output.Map;int index=(int)((e.Y-b.Y)/b.Height*m.Rows)*m.Columns+(int)((e.X-b.X)/b.Width*m.Columns);
        if(index<Shown&&index<m.Cells.Count)Selected(m.Cells[index]);
    }
}
