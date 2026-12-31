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

partial class LiveView:LabForm {
    readonly LiveEngine engine;
    readonly LiveProject project;
    Visit Here {get{return project.Visits[project.Current];}}
    LiveFrame frame,next;
    Bitmap original;
    int tile=-1;
    LiveRequest pending;
    readonly Random rng=new Random();
    readonly FlowLayoutPanel panel=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Padding=new Padding(6,3,0,0),BackColor=Color.FromArgb(26,39,53)};
    readonly ComboBox mode=new ComboBox{Width=134,FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly NumericUpDown speed=new NumericUpDown{Minimum=0.25M,Maximum=5,Increment=.25M,DecimalPlaces=2,Value=1,Width=62};
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=15};
    readonly Stopwatch watch=Stopwatch.StartNew();
    double last,stage,rest,painted;
    bool diving,automatic,paused,down,debug,loading,early=true;
    Point anchor;
    string notice="";
    Button play;
    readonly Queue<double> times=new Queue<double>();
    int failures,prepared,arrivals;
    public Action<LiveMap> SavePicture;
    public Action SaveProject;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern int GetGuiResources(IntPtr process,int flags);
    public static int Gdi(){using(var p=Process.GetCurrentProcess())return GetGuiResources(p.Handle,0);}
    public LiveView(LiveEngine e,LiveFrame first,bool start){
        engine=e;project=e.P;frame=first.Copy();
        Text="無限モザイク  /  PHOTO MOSAIC LAB  1.1.3";
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1152,720);MinimumSize=new Size(740,480);
        Font=new Font("Yu Gothic UI",10);BackColor=Color.FromArgb(9,17,26);DoubleBuffered=true;KeyPreview=true;
        Controls.Add(panel);
        Add("← 戻る",Back);Add("最初",()=>Jump(0));Add("全体",Fit);Add("履歴",History);
        Add("☆",()=>{Here.Star=!Here.Star;notice=Here.Star?"お気に入りに追加":"お気に入りを解除";});
        mode.Items.AddRange(new object[]{"ゆっくり鑑賞","標準","連続ズーム","ランダム探索","未発見写真優先"});mode.SelectedIndex=1;
        panel.Controls.Add(mode);panel.Controls.Add(new Label{Text="速度",AutoSize=true,ForeColor=Color.White,Margin=new Padding(2,6,0,0)});panel.Controls.Add(speed);
        play=Add("▶ 自動",Play);Add("停止",Stop);
        Add("画像保存",()=>RunDialog(()=>SavePicture(frame.Map)));
        Add("作品保存",()=>RunDialog(SaveProject));Add("全画面",Full);Add("メニューを隠す（H）",()=>SetMenu(false));
        Controls.Add(restore);restore.Click+=delegate{SetMenu(true);};restore.SizeChanged+=delegate{PositionRestore();};
        Resize+=delegate{PositionRestore();Invalidate();};
        KeyDown+=(s,a)=>{
            if(MenuKey(a.KeyData)){a.SuppressKeyPress=true;return;}
            if(a.KeyCode==Keys.F11)Full();
            if(a.KeyCode==Keys.F12)debug=!debug;
            if(a.KeyCode==Keys.F8){early=!early;Stop();}
            if(a.KeyCode==Keys.Escape){Stop();if(FormBorderStyle==FormBorderStyle.None)Full();}
            if(a.KeyCode==Keys.Back)Back();
            if(a.KeyCode==Keys.Space){a.SuppressKeyPress=true;Play();}
        };
        MouseDown+=(s,a)=>{if(a.Button==MouseButtons.Left){Stop();down=true;anchor=a.Location;Capture=true;}else Back();};
        MouseMove+=(s,a)=>{
            if(!down||!Capture)return;
            RectangleF r=BoundsOf(Here);
            Here.U=Clamp(Here.U-(a.X-anchor.X)/r.Width);Here.V=Clamp(Here.V-(a.Y-anchor.Y)/r.Height);anchor=a.Location;
            Invalidate();
        };
        MouseUp+=(s,a)=>{down=false;Capture=false;};
        MouseDoubleClick+=(s,a)=>{if(a.Button==MouseButtons.Left){down=false;SelectTile(At(a.Location),true);}};
        MouseWheel+=(s,a)=>WheelAt(a.Location,a.Delta);
        tick.Tick+=delegate{
            try{Advance();}catch(Exception ex){Log("鑑賞タイマー",ex);throw;}
        };
        Shown+=delegate{if(start)Play();last=watch.Elapsed.TotalMilliseconds;tick.Start();};
        
    }
    bool closing,menuHidden;
    long hintUntil;
    readonly Button restore=new Button{Text="メニュー表示",AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
        ForeColor=Color.White,BackColor=Color.FromArgb(38,61,76),FlatStyle=FlatStyle.Flat,Visible=false};
    void PositionRestore(){restore.Location=new Point(Math.Max(0,ClientSize.Width-restore.Width-12),10);}
    void SetMenu(bool visible){
        if(closing)return;
        menuHidden=!visible;
        mode.DroppedDown=false;
        panel.Visible=visible;
        restore.Visible=!visible;
        hintUntil=visible?0:watch.ElapsedMilliseconds+4500;
        if(menuHidden){PositionRestore();restore.BringToFront();}
        ActiveControl=null;Focus();Invalidate();
    }
    bool MenuKey(Keys key){
        if(closing||!Enabled)return false;
        if(key==Keys.Escape&&menuHidden){SetMenu(true);return true;}
        if(key!=Keys.H)return false;
        if(ActiveControl is TextBoxBase||(!menuHidden&&speed.ContainsFocus))return false;
        SetMenu(menuHidden);return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        return MenuKey(keyData)||base.ProcessCmdKey(ref msg,keyData);
    }
    internal void Log(string operation,Exception ex){
        int depth=0;
        for(int i=project.Current;i>=0;i=project.Visits[i].Parent)depth++;
        StudioLog.Write(operation,ex,string.Format("depth={0} auto={1} paused={2} generation={3} closing={4}",
            depth,automatic,paused,pending==null?"idle":loading?"restore":diving?"zoom":"prefetch",closing));
    }
    void Shutdown(){
        if(closing)return;
        closing=true;tick.Stop();Cancel();
        tick.Dispose();raster.Dispose();
        #if LAB8
        if(surface!=null)surface.Dispose();
        #endif
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        base.OnFormClosing(e);
        if(e.Cancel)return;
        try{Shutdown();}catch(Exception ex){Log("鑑賞終了",ex);throw;}
    }
    // ShowDialog keeps the form alive until its owner has taken the last complete frame.
    internal LiveFrame TakeFrame(){
        if(!closing||frame==null)throw new InvalidOperationException("完成画像の引き渡しができません。");
        var value=frame;frame=null;return value;
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            Shutdown();
            if(frame!=null){frame.Dispose();frame=null;}
        }
        base.Dispose(disposing);
    }
    Button Add(string name,Action action){
        var b=new Button{Text=name,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Color.FromArgb(38,61,76),Height=32};
        b.FlatAppearance.BorderSize=0;panel.Controls.Add(b);b.Click+=delegate{if(!closing)action();};return b;
    }
    void RunDialog(Action action){
        tick.Stop();try{if(action!=null)action();}finally{if(!closing){last=watch.Elapsed.TotalMilliseconds;tick.Start();}}
    }
    void Full(){
        bool enter=FormBorderStyle!=FormBorderStyle.None;
        WindowState=FormWindowState.Normal;FormBorderStyle=enter?FormBorderStyle.None:FormBorderStyle.Sizable;
        if(enter)WindowState=FormWindowState.Maximized;
    }
    void Play(){
        if(automatic)paused=!paused;
        else{automatic=true;paused=false;rest=0;}
        play.Text=paused?"▶ 再開":"Ⅱ 休止";
    }
    void Stop(){Cancel();Invalidate();automatic=paused=false;play.Text="▶ 自動";}
    void Fit(){Stop();Here.Zoom=1;Here.U=Here.V=.5f;Invalidate();}
    void Cancel(){
        if(pending!=null){pending.Dispose();pending=null;}
        if(next!=null){next.Dispose();next=null;}
        if(original!=null){original.Dispose();original=null;}
        tile=-1;diving=loading=false;stage=0;notice="";
    }
    void History(){
        Stop();
        using(var f=new LabForm{Text="履歴  /  ★ お気に入りを含む   •   ダブルクリックで移動",Size=new Size(550,440),StartPosition=FormStartPosition.CenterParent,Font=Font})
        using(var list=new ListBox{Dock=DockStyle.Fill}){
            int i=0;
            foreach(var v in project.Visits)list.Items.Add((v.Star?"★ ":"　 ")+(++i)+"    "+Path.GetFileName(engine.Source(v.Id).Path)+"    "+v.Columns+" × "+v.Rows);
            list.SelectedIndex=project.Current;
            f.Controls.Add(list);list.DoubleClick+=delegate{f.DialogResult=DialogResult.OK;};
            if(f.ShowDialog(this)==DialogResult.OK&&list.SelectedIndex>=0)Jump(list.SelectedIndex);
        }
    }
    void Back(){if(Here.Parent>=0)Jump(Here.Parent);else Fit();}
    void Jump(int index){
        if(closing)return;
        Stop();loading=true;
        var visit=project.Visits[index];var source=engine;
        pending=new LiveRequest(index,(ct,ready)=>{
            var m=visit.Map;
            return source.Prepare(m.Target,m.Seed,null,ct,null,m);
        });
    }
    void Receive(){
        if(pending==null)return;
        Bitmap photo;LiveFrame ready;Exception failure;
        bool done=pending.Read(out photo,out ready,out failure);
        if(photo!=null)original=photo;
        if(!done)return;
        if(failure!=null){
            Log("鑑賞画像の準備",failure);
            Stop();failures++;notice=failure.Message;return;
        }
        int index=pending.Index;
        pending.Dispose();pending=null;
        if(index<0)next=ready;
        else{
            frame.Dispose();frame=ready;project.Current=index;loading=false;Invalidate();
        }
    }
    static float Clamp(float f){return Math.Min(1,Math.Max(0,f));}
    RectangleF Area {get{return new RectangleF(0,panel.Visible?panel.Height:0,ClientSize.Width,ClientSize.Height-(panel.Visible?panel.Height:0));}}
    RectangleF BoundsOf(Visit v){
        var r=Area;var size=engine.Source(v.Id).Oriented();
        if(project.ManualRows>0)size=new Size(v.Columns,v.Rows);
        float scale=Math.Min(r.Width/size.Width,r.Height/size.Height)*v.Zoom;
        float w=size.Width*scale,h=size.Height*scale;
        return new RectangleF(r.Width/2-w*v.U,r.Y+r.Height/2-h*v.V,w,h);
    }
    int At(Point point){
        var r=BoundsOf(Here);var m=frame.Map;
        if(!r.Contains(point))return -1;
        return Math.Min(m.Y-1,(int)((point.Y-r.Y)/r.Height*m.Y))*m.X+Math.Min(m.X-1,(int)((point.X-r.X)/r.Width*m.X));
    }
    void WheelAt(Point point,int delta){
        if(closing)return;
        if(automatic||diving||loading)Stop();
        if(delta<0&&Here.Zoom<=1.001f){Back();return;}
        var r=BoundsOf(Here);int k=At(point);
        if(k<0)return;
        float before=Here.Zoom;
        Here.Zoom=Math.Min(frame.Map.X*2,Math.Max(1,Here.Zoom*(float)Math.Pow(1.23,delta/120d)));
        float a=1-before/Here.Zoom;
        Here.U=Clamp(Here.U+a*((point.X-r.X)/r.Width-Here.U));
        Here.V=Clamp(Here.V+a*((point.Y-r.Y)/r.Height-Here.V));
        if(Here.Zoom==1){Fit();return;}
        float width=BoundsOf(Here).Width/frame.Map.X;
        if(delta>0&&width>Math.Min(Area.Width,Area.Height)*.48f)SelectTile(k,true);
        else if(early&&width>=48)SelectTile(k,false);
        else Cancel();
        Invalidate();
    }
    void SelectTile(int k,bool enter){
        if(closing||k<0)return;
        if(tile==k){diving|=enter;return;}
        Cancel();tile=k;diving=enter;
        int id=frame.Map.Tiles[k];
        int seed=project.Mode=="ランダム"?rng.Next():project.Options.Seed;
        int[] past=null;
        if(project.Mode=="多様性"){
            past=new int[engine.Pool.Count];
            for(int i=project.Current,j=0;i>=0&&j<5;i=project.Visits[i].Parent,j++)
                foreach(int used in project.Visits[i].Map.Tiles)past[used]++;
        }
        var source=engine;
        pending=new LiveRequest(-1,(ct,ready)=>source.Prepare(id,seed,past,ct,ready));
    }
    int Choose(){
        var m=frame.Map;int best=0,rank=5,matches=0;
        var seen=new HashSet<int>(project.Visits.Select(v=>v.Id));
        var avoid=new HashSet<int>(project.Visits.Skip(Math.Max(0,project.Visits.Count-8)).Select(v=>v.Id)){frame.Map.Target};
        bool discover=mode.SelectedIndex==4;
        for(int k=0;k<m.Tiles.Length;k++){
            int id=m.Tiles[k],score=id==m.Target?4:avoid.Contains(id)?3:discover&&seen.Contains(id)?2:0;
            if(score<rank){rank=score;matches=0;}
            if(score==rank&&rng.Next(++matches)==0)best=k;
        }
        return best;
    }

    void Advance(){
        if(closing)return;
        if(hintUntil!=0&&watch.ElapsedMilliseconds>=hintUntil){hintUntil=0;Invalidate();}
        Receive();
        double now=watch.Elapsed.TotalMilliseconds;
        double dt=Math.Min(100,now-last)*(double)speed.Value;last=now;
        if(paused)return;
        double rate=automatic?new[]{.55,1,1.65,1,1}[mode.SelectedIndex]:1.7;
        if(automatic&&!diving&&!loading){
            rest+=dt*rate;
            if(tile<0&&early)SelectTile(Choose(),false);
            if(rest>=1250){if(tile<0)SelectTile(Choose(),true);else diving=true;}
        }
        if(diving){
            double old=stage;
            stage+=dt*rate;
            if(original==null&&next==null)stage=Math.Min(250,stage);
            if(old<1800&&stage>=1800){arrivals++;if(next!=null)prepared++;}
            if(next==null)stage=Math.Min(stage,1800);
            if(stage>=2600&&next!=null){
                frame.Dispose();frame=next;next=null;
                project.Visits.Add(new Visit{Map=frame.Map,Parent=project.Current});
                project.Current=project.Visits.Count-1;Cancel();rest=0;
                try{engine.TrimHistory();}catch(IOException ex){Stop();notice=ex.Message;}
            }
        }
        if(automatic||diving||loading||tile>=0||debug||notice!="")Invalidate();
        #if LAB8
        if(Trial!=null){
            if(surface==null)surface=new Bitmap(Width,Height);
            if(Record)DrawToBitmap(surface,new Rectangle(Point.Empty,surface.Size));
            else using(var g=Graphics.FromImage(surface)){g.Clear(BackColor);OnPaint(new PaintEventArgs(g,ClientRectangle));}
            Color c=surface.GetPixel(Width/2,Height/2);
            if(c.ToArgb()==Color.White.ToArgb()||c.ToArgb()==Color.Black.ToArgb()||c.ToArgb()==BackColor.ToArgb()){
                bool blank=true;
                for(int i=3;i<=7;i++)for(int j=3;j<=7;j++)if(surface.GetPixel(Width*i/10,Height*j/10)!=c)blank=false;
                if(blank)Suspect++;
            }
            Trial(this);
        }
        #endif
    }
    static float Ease(double t){float x=Clamp((float)t);return x*x*(3-2*x);}
    static RectangleF Mix(RectangleF a,RectangleF b,float t){
        return new RectangleF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t,a.Width+(b.Width-a.Width)*t,a.Height+(b.Height-a.Height)*t);
    }
    readonly LiveRaster raster=new LiveRaster();
    void Render(){
        var r=BoundsOf(Here);var m=frame.Map;
        Bitmap hi=original??(next==null?null:next.Original);
        if(tile<0||hi==null){raster.Paint(frame.Preview,r,1,Area);return;}
        var p=engine.Pool[m.Tiles[tile]];var crop=p.Crop;
        float w=r.Width/m.X,h=r.Height/m.Y;
        var cell=new RectangleF(r.X+tile%m.X*w,r.Y+tile/m.X*h,w,h);
        float fw=w/(float)crop[2],fh=h/(float)crop[3];
        var full=new RectangleF(cell.X-fw*(float)crop[0],cell.Y-fh*(float)crop[1],fw,fh);
        var a=Area;float ratio=Math.Min(a.Width/hi.Width,a.Height/hi.Height);
        var end=new RectangleF((a.Width-hi.Width*ratio)/2,a.Y+(a.Height-hi.Height*ratio)/2,hi.Width*ratio,hi.Height*ratio);
        float t=Ease(stage/1300),fade=Ease((stage-1800)/800);
        var dest=Mix(full,end,t);
        float sx=dest.Width/fw,sy=dest.Height/fh;
        var world=new RectangleF(dest.X+(r.X-full.X)*sx,dest.Y+(r.Y-full.Y)*sy,r.Width*sx,r.Height*sy);
        if(t<1)raster.Paint(frame.Preview,world,1-Ease((stage-600)/700),Area);
        var clip=new RectangleF(dest.X+(cell.X-full.X)*sx,dest.Y+(cell.Y-full.Y)*sy,w*sx,h*sy);
        var reveal=RectangleF.Intersect(Area,Mix(clip,dest,Ease((stage-420)/880)));
        raster.Paint(hi,dest,1,reveal,m.Colors[tile],(int)((1-t)*project.Options.Tint*2.56));
        if(next!=null)raster.Paint(next.Preview,end,fade,Area);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(closing)return;
        double now=watch.Elapsed.TotalMilliseconds;
        if(painted>0){times.Enqueue(now-painted);if(times.Count>50000)times.Dequeue();}painted=now;
        if(ClientSize.Width<1||Area.Height<1)return;
        try{
            raster.Start(ClientSize,BackColor);
            try{Render();}finally{raster.End();}
            e.Graphics.DrawImageUnscaled(raster.Canvas,0,0);
        }catch(Exception ex){Log("鑑賞描画",ex);throw;}
        if(panel.Visible){
            string msg=notice!=""?notice:loading?"復元中…":stage>=1800&&next==null?"次の作品を準備中…":
                (Here.Star?"★ ":"")+"作品 "+(project.Current+1)+"   /   ホイールで拡大・縮小    ドラッグで移動    ダブルクリックで次へ    H で操作を隠す";
            using(var b=new SolidBrush(Color.FromArgb(190,BackColor)))e.Graphics.FillRectangle(b,0,ClientSize.Height-30,ClientSize.Width,30);
            e.Graphics.DrawString(msg,Font,Brushes.White,14,ClientSize.Height-26);
        }
        else if(hintUntil>0){
            var rect=new Rectangle(0,ClientSize.Height-2*Font.Height-14,ClientSize.Width,2*Font.Height+14);
            using(var b=new SolidBrush(Color.FromArgb(215,BackColor)))e.Graphics.FillRectangle(b,rect);
            TextRenderer.DrawText(e.Graphics,"Hキー・Escキー、または右上のボタンでメニューを再表示できます。",
                Font,rect,Color.White,TextFormatFlags.WordBreak|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
        if(debug)e.Graphics.DrawString(Stats(),Font,Brushes.Yellow,10,Area.Y+6);
    }
    public string Stats(){
        var sorted=times.OrderBy(x=>x).ToArray();
        using(var proc=Process.GetCurrentProcess())
            return string.Format("DEBUG LAB  D   {0} visits   {1} ms/gen   cache {2}/{3}   F8 prefetch {4} {5}/{6}   errors {7}\n{8:F1} fps   p95 {9:F1} ms   max {10:F1} ms   RAM {11}/{12} MiB   GDI {13}   export {14} ms",
                project.Visits.Count,engine.TotalMs/Math.Max(1,engine.Generated),engine.Hits,engine.Requests,early,prepared,arrivals,failures,
                sorted.Length==0?0:1000/Math.Max(.01,sorted.Average()),sorted.Length==0?0:sorted[(int)(sorted.Length*.95)],sorted.LastOrDefault(),
                proc.WorkingSet64>>20,proc.PeakWorkingSet64>>20,Gdi(),engine.ExportMs);
    }
    #if LAB8
    public bool Record;public Bitmap surface;public int Suspect;
    public Action<LiveView> Trial;
    public void Accelerate(bool prefetch){speed.Value=5;early=prefetch;}
    public int Depth {get{return project.Visits.Count;}}
    public void CheckBack(){Back();}
    #endif
}