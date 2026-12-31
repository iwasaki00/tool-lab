using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Diagnostics;
using System.Reflection;

[assembly:AssemblyVersion("1.1.3.0")]
[assembly:AssemblyFileVersion("1.1.3.0")]
[assembly:AssemblyInformationalVersion("1.1.3.0")]
[assembly:AssemblyProduct("PHOTO MOSAIC LAB")]
partial class MainWindow:LabForm {
    static Color ink=Color.FromArgb(26,41,56),accent=Color.FromArgb(9,116,106),paper=Color.FromArgb(242,246,248);
    Preview view=new Preview();
    NumericUpDown cols=Num(1,400,40),rows=Num(1,400,30),pixels=Num(8,512,48),tint=Num(0,100,25),
        limit=Num(0,160000,0),distance=Num(0,20,1),seed=Num(0,int.MaxValue,42),speed=Num(1,5000,150);
    Choice mode=new Choice("A　平均色","B　部分色 2 × 2","B　部分色 4 × 4"),crop=new Choice("中央切り抜き","全体を収める");
    Label count=LabelOf("素材　0 枚"),state=LabelOf("準備完了"),size=LabelOf(""),selection=LabelOf("タイルをクリックすると素材の詳細を表示");
    Button bg,stop,play;
    ProgressBar bar=new ProgressBar{Width=140,Height=18,Margin=new Padding(8,7,8,0)};
    FlowLayoutPanel sidebar,header;
    System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=33};
    List<Photo> photos=new List<Photo>();
    Photo target;
    string work=Guid.NewGuid().ToString("N");
    List<string> errors=new List<string>();
    string analysis="未実行",output="未出力",comparison="";
    CancellationTokenSource cancel;
    int background=-1;
    bool dirty,setting;
    static NumericUpDown Num(int min,int max,int val){return new NumericUpDown{Minimum=min,Maximum=max,Value=val,Width=96,TextAlign=HorizontalAlignment.Right};}
    class Choice:Button {
        int selected=-1;
        readonly string[] labels;
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        public event EventHandler SelectedIndexChanged=delegate{};
        public string Value{get{return labels[selected];}}
        public int SelectedIndex {
            get{return selected;}
            set{
                if(value==selected)return;
                selected=value;Text=labels[value]+"  ▾";SelectedIndexChanged(this,EventArgs.Empty);
            }
        }
        public Choice(params string[] items){
            labels=items;Width=151;Height=27;BackColor=Color.White;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            foreach(var label in items)menu.Items.Add(label,null,(s,e)=>SelectedIndex=Array.IndexOf(labels,label));
            Click+=(s,e)=>menu.Show(this,0,Height);
            Disposed+=(s,e)=>menu.Dispose();SelectedIndex=0;
        }
    }
    static Label LabelOf(string s){return new Label{Text=s,AutoSize=true,Margin=new Padding(5,6,4,2)};}
    static FlowLayoutPanel Strip(Color color,int height){
        return new FlowLayoutPanel{BackColor=color,Dock=DockStyle.Top,Height=height,Padding=new Padding(7,4,0,0),WrapContents=false};
    }
    static Button Btn(string title,Action action,bool main=false){
        var b=new Button{Text=title,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlatStyle=FlatStyle.Flat,
            Padding=new Padding(7,2,7,2),BackColor=main?accent:Color.White,ForeColor=main?Color.White:ink,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>action();return b;
    }
    void Field(string title,Control c){
        var row=Strip(paper,33);row.Dock=DockStyle.None;row.Width=290;row.Padding=new Padding(0);row.Margin=Padding.Empty;
        var l=LabelOf(title);l.AutoSize=false;l.Size=new Size(119,25);row.Controls.Add(l);row.Controls.Add(c);sidebar.Controls.Add(row);
    }
    void Section(string title){
        var l=LabelOf(title);l.ForeColor=accent;l.Font=new Font(Font,FontStyle.Bold);l.Margin=new Padding(5,11,0,5);sidebar.Controls.Add(l);
    }
    public MainWindow(){
        Text="PHOTO MOSAIC LAB   /   v1.1.3   —   FINAL RELEASE";Font=new Font("Yu Gothic UI",10);ForeColor=ink;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(1290,860);MinimumSize=new Size(1080,680);StartPosition=FormStartPosition.CenterScreen;
        header=Strip(ink,54);header.Padding=new Padding(12,8,0,0);
        var logo=LabelOf("PHOTO  MOSAIC  LAB    /    1.1.3    ");logo.ForeColor=Color.White;logo.Font=new Font("Segoe UI",12,FontStyle.Bold);
        header.Controls.AddRange(new Control[]{logo,Btn("目標画像",PickTarget,true),Btn("＋ 素材ファイル",PickFiles),Btn("＋ フォルダ",PickFolder),
            Btn("開く",OpenProject),Btn("設定保存",()=>Save("pml")),Btn("DEBUG LAB",DebugLab,true),Btn("エラー一覧",()=>ShowText("読み込みエラー",errors.Count==0?"なし":string.Join("\r\n",errors)))});
        header.Controls.Add(Btn("作品管理",Manage,true));
        header.Controls.Add(Btn("かんたん作成",SimpleMode,true));
        header.Controls.Add(Btn("素材バンク",ShowBank,true));
        header.AutoScroll=true;
        sidebar=Strip(paper,0);sidebar.Dock=DockStyle.Left;sidebar.FlowDirection=FlowDirection.TopDown;sidebar.AutoScroll=true;sidebar.Width=321;sidebar.Padding=new Padding(12,6,0,10);
        sidebar.Controls.Add(Btn("メインメニュー  /  HOME",Home9,true));
        sidebar.Controls.Add(Btn("ゲームを作る  /  DISCOVERY",Games9,true));
        sidebar.Controls.Add(Btn("動画制作  /  CINEMA STUDIO",()=>OpenCinema(this),true));
        sidebar.Controls.Add(Btn("素材バンク  /  AUTO WORLD",ShowBank,true));
        Section("01    素材ライブラリ");
        count.AutoSize=false;count.Width=124;count.Height=25;count.TextAlign=ContentAlignment.MiddleLeft;
        var line=Strip(paper,39);line.Dock=DockStyle.None;line.Width=286;line.Padding=Padding.Empty;
        line.Controls.AddRange(new Control[]{count,Btn("一覧",Library),Btn("解除",ClearPhotos)});sidebar.Controls.Add(line);
        Field("トリミング",crop);bg=Btn("背景色を選択",ChooseColor);Field("透過・余白",bg);
        Section("02    モザイク設定");
        mode.SelectedIndex=2;
        Field("生成方式",mode);Field("横の分割数",cols);Field("縦の分割数",rows);Field("タイル辺  px",pixels);
        Field("色補正  %",tint);Field("上限  0 = 無制限",limit);Field("近接抑制  マス",distance);Field("乱数シード",seed);
        size.ForeColor=accent;sidebar.Controls.Add(size);
        var run=Btn("モザイクを生成",()=>Generate(false),true);run.AutoSize=false;run.Size=new Size(277,42);sidebar.Controls.Add(run);
        Section("03    保存・出力");
        var export=Strip(paper,43);export.Dock=DockStyle.None;export.Width=286;export.Padding=Padding.Empty;
        foreach(string ext in new[]{"PNG","JPEG","配置 JSON"})export.Controls.Add(Btn(ext,()=>Save(ext=="PNG"?"png":ext=="JPEG"?"jpg":"json")));
        sidebar.Controls.Add(export);
        Section("04    作品ネットワーク");
        var quick=Strip(paper,44);quick.Dock=DockStyle.None;quick.Width=290;quick.Padding=Padding.Empty;
        quick.Controls.Add(Btn("かんたん作成",SimpleMode,true));quick.Controls.Add(Btn("LAN 閲覧",()=>OpenViewer(this,null,true)));sidebar.Controls.Add(quick);
        var samples=Strip(paper,44);samples.Dock=DockStyle.None;samples.Width=290;samples.Padding=Padding.Empty;
        foreach(int n in new[]{10,30,100})samples.Controls.Add(Btn(n+" 作品",()=>OpenSample(n)));
        sidebar.Controls.Add(samples);
        var center=new Panel{Dock=DockStyle.Fill};
        var tools=Strip(Color.FromArgb(216,226,232),46);
        play=Btn("配置再生",Animate);
        speed.Width=74;speed.Margin=new Padding(3,6,0,0);
        tools.Controls.AddRange(new Control[]{Btn("目標",()=>Display(0)),Btn("結果",()=>Display(1)),Btn("左右比較",()=>Display(2)),Btn("全体表示",view.ResetView),play,speed,LabelOf("枚 / 秒")});
        var info=Strip(Color.FromArgb(220,231,235),37);info.Dock=DockStyle.Bottom;info.Controls.Add(selection);
        center.Controls.AddRange(new Control[]{view,tools,info});
        var footer=Strip(ink,45);footer.Dock=DockStyle.Bottom;state.ForeColor=Color.White;
        stop=Btn("キャンセル",()=>cancel.Cancel());stop.Enabled=false;
        footer.Controls.AddRange(new Control[]{stop,bar,state});
        Controls.AddRange(new Control[]{center,sidebar,header,footer});
        foreach(var c in new[]{cols,rows,pixels,tint,limit,distance,seed})c.ValueChanged+=(s,e)=>Changed(false);
        crop.SelectedIndexChanged+=(s,e)=>Changed(true);mode.SelectedIndexChanged+=(s,e)=>Changed(false);
        view.Selected=c=>Detail(photos.First(a=>a.Id==c.MaterialId));
        AllowDrop=true;DragEnter+=(s,e)=>e.Effect=cancel==null&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
        DragDrop+=(s,e)=>Import((string[])e.Data.GetData(DataFormats.FileDrop),null,false);
        timer.Tick+=(s,e)=>TickAnimation();
        FormClosing+=(s,e)=>{if(cancel!=null){cancel.Cancel();e.Cancel=true;state.Text="キャンセル後にもう一度閉じてください。";}};
        Changed(false);
    }
    void ChooseColor(){
        using(var d=new ColorDialog{Color=Color.FromArgb(background)})if(d.ShowDialog()==DialogResult.OK){
            background=d.Color.ToArgb();Changed(true);
        }
    }
    Settings Options(){return new Settings{Columns=(int)cols.Value,Rows=(int)rows.Value,Pixels=(int)pixels.Value,Tint=(int)tint.Value,
        Limit=(int)limit.Value,Distance=(int)distance.Value,Seed=(int)seed.Value,Mode=1<<mode.SelectedIndex,Fit=crop.SelectedIndex==1,Background=background};}
    void SetOptions(Settings o){
        setting=true;cols.Value=o.Columns;rows.Value=o.Rows;pixels.Value=o.Pixels;tint.Value=o.Tint;limit.Value=o.Limit;distance.Value=o.Distance;
        seed.Value=o.Seed;mode.SelectedIndex=o.Mode==1?0:o.Mode==2?1:2;crop.SelectedIndex=o.Fit?1:0;background=o.Background;setting=false;
    }
    void Changed(bool reanalyze){
        if(setting)return;
        if(reanalyze)dirty=true;
        var o=Options();size.Text=string.Format("{0} × {1} px    推定 {2:N0} MiB",o.Columns*o.Pixels,o.Rows*o.Pixels,o.Memory/1048576d);
        bg.BackColor=Color.FromArgb(background);bg.ForeColor=bg.BackColor.GetBrightness()<.5?Color.White:ink;
        bg.Text="色変更  #"+(background&0xffffff).ToString("X6");
        count.Text="素材   "+photos.Count.ToString("N0")+" 枚";
        ResetAnimation();
        if(view.Output!=null){view.Output.Dispose();view.Output=null;}
        comparison="";output="未出力";view.ResetView();
    }
    void Display(int m){ResetAnimation();view.Mode=m;view.Invalidate();}
    void ResetAnimation(){timer.Stop();play.Text="配置再生";view.Shown=int.MaxValue;}
    double fraction;
    void Animate(){
        if(view.Output==null)return;
        if(timer.Enabled){timer.Stop();play.Text="再開";return;}
        if(view.Shown==int.MaxValue){view.Shown=0;fraction=0;view.Mode=1;}
        timer.Start();play.Text="一時停止";
    }
    void TickAnimation(){
        fraction+=(double)speed.Value*timer.Interval/1000;
        view.Shown+=(int)fraction;fraction-=(int)fraction;
        if(view.Shown>=view.Output.Map.Cells.Count)ResetAnimation();view.Invalidate();
    }
    [STAThread] static int Main(string[] args){
#if LAB8
        if(args.Length==2&&args[0]=="--final-check"){Application.EnableVisualStyles();return FinalCheck.Run(args[1]);}
        if(args.Length==1&&args[0]=="--trial9"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return Trial9.Run();}
        if(args.Length==2&&args[0]=="--cinema-test"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return CinemaTest.Run(args[1]);}
#endif
#if LAB7
        if(args.Length==2&&args[0]=="--mega")return Trial7.Run(args[1]);
#endif
        if(args.Length==2&&args[0]=="--studio")return StudioTrial.Run(args[1]);
        if(args.Length==2&&args[0]=="--compare5")return BankTrial.Run(args[1]);
        if(args.Length==2&&args[0]=="--bank-test")return BankTrial.Scale(args[1]);
        if(args.Length==3&&args[0]=="--flowers")return FlowerTrial.Run(args[1],args[2]);
        if(args.Length==2&&args[0]=="--world-test")return WorldTrial.Test(args[1]);
        if(args.Length==3&&args[0]=="--fixture"){
            try{Hybrid.Fixture(args[1],"viewer",args[2]);return 0;}
            catch(Exception ex){File.WriteAllText(Path.Combine(args[2],"error.txt"),ex.ToString());return 1;}
        }
        if(args.Length==2&&args[0]=="--demo"){
            try{Demo.Run(args[1],Path.Combine(Application.StartupPath,"viewer"));return 0;}
            catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"error.txt"),ex.ToString());return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        #if LAB8
        if(args.Length==2&&args[0]=="--live-test")return LiveTest.Run(args[1]);
        #endif
        if(args.Length==0){Application.Run(new StudioHome());return 0;}
        if(args.Length==2&&args[0]=="--screen5")return BankWindow.CaptureBank(args[1]);
        using(var w=new MainWindow()){
            int exit=0;
            if(args.Length==2&&args[0]=="--simple-test")w.Shown+=(s,e)=>w.BeginInvoke(new Action(async ()=>{
                string dir=Path.GetFullPath(args[1]);
                try{
                    if(Directory.Exists(dir))throw new IOException("新しい試験フォルダが必要です");
                    Directory.CreateDirectory(dir);
                    Images.Cache=Path.Combine(dir,"cache");
                    var project=await Task.Run(()=>Lab.Create(dir,60,CancellationToken.None,v=>{}));
                    using(var shot=new Bitmap(w.Width,w.Height)){w.DrawToBitmap(shot,new Rectangle(0,0,w.Width,w.Height));shot.Save(Path.Combine(dir,"windows.png"));}
                    using(var wizard=new Simple(w,dir)){
                        wizard.Show(w);
                        await wizard.Trial(Path.GetDirectoryName(project.Target),project.Target);
                        wizard.Close();
                    }
                }catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failure-"+Guid.NewGuid()+".txt"),ex.ToString());exit=1;}
                w.Close();
            }));
            if(args.Length==2&&args[0]=="--network-test")w.Shown+=(s,e)=>w.BeginInvoke(new Action(()=>{
                try{w.NetworkCheck(args[1]);}catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"error.txt"),ex.ToString());exit=1;}
                w.Close();
            }));
            if(args.Length==3&&args[0]=="--zoom-check")w.Shown+=(s,e)=>w.BeginInvoke(new Action(()=>{
                try{w.ZoomChecks(args[1],args[2]);}
                catch(Exception ex){File.WriteAllText(Path.Combine(args[2],"problem.txt"),ex.ToString());exit=1;}
                w.Close();
            }));
            if(args.Length==2&&(args[0]=="--test"||args[0]=="--restore-test"))w.Shown+=(s,e)=>w.BeginInvoke(new Action(async ()=>{
                try{
                    if(args[0]=="--test")Lab.Run(w,args[1]);
                    else{
                        Images.Cache=Path.Combine(args[1],"cache");
                        await w.TestRestore(args[1]);
                    }
                }catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"error.txt"),ex.ToString());exit=1;}
                w.Close();
            }));
            Application.Run(w);return exit;
        }
    }
}