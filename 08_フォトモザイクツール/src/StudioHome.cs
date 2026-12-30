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

partial class StudioHome:Form {
    static readonly Color Ink=Color.FromArgb(23,44,59),Teal=Color.FromArgb(0,111,107);
    const string DemoLabel="ANIMAL WORLD   /   選定済みの動物写真";
    static readonly string Recent=Path.Combine(LiveEngine.Home,"folders.txt");
    readonly Panel body=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
    readonly Label info=new Label{Dock=DockStyle.Bottom,Height=44,Padding=new Padding(14,8,0,0)};
    readonly ProgressBar bar=new ProgressBar{Dock=DockStyle.Bottom,Height=5};
    readonly Button cancel=new Button{Text="中止",Dock=DockStyle.Bottom,Height=34,Visible=false};
    readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer{Interval=200};
    readonly Stopwatch elapsed=new Stopwatch();
    CancellationTokenSource busy;
    volatile string message;
    volatile int percent;
    List<Photo> pool;
    string[] roots;
    string goal;
    internal bool Testing {get;set;}
    bool sample;
    LiveFrame first;
    LiveEngine engine;
    ComboBox path,quality,policy,registered;
    NumericUpDown columns,tint;
    Size goalSize;
    Action refreshGrid;
    int goalVersion;
    Label count,target,dimensions;
    ListBox folders;
    PictureBox preview;
    readonly Panel header=new Panel{Dock=DockStyle.Top};
    readonly Label titleLabel=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
    readonly Button homeButton=new Button{Text="メニュー",AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
        BackColor=Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Anchor=AnchorStyles.Right};
    readonly float scaleFactor,fontFactor;
    int Px(int value){return (int)Math.Round(value*scaleFactor);}
    public StudioHome():this(0){}
    internal StudioHome(float simulated){
        AutoScaleMode=AutoScaleMode.None;
        using(var g=CreateGraphics()){
            scaleFactor=simulated>0?simulated:g.DpiX/96f;
            fontFactor=simulated>0?simulated*96/g.DpiX:1;
        }
        Text="PHOTO MOSAIC LAB   /   v1.1.2   REALTIME MOSAIC STUDIO";
        Font=new Font("Yu Gothic UI",11*fontFactor);BackColor=Color.FromArgb(244,247,247);ForeColor=Ink;
        StartPosition=FormStartPosition.CenterScreen;var work=Screen.FromControl(this).WorkingArea;
        MinimumSize=new Size(Math.Min(650,work.Width),Math.Min(460,work.Height));
        ClientSize=new Size(Math.Min(Px(900),work.Width-30),Math.Min(Px(710),work.Height-70));
        info.Height=Px(44);cancel.Height=Px(34);
        // Keep navigation outside the scrollable canvas, in its own measured column.
        header.Height=Px(105);
        var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(Px(34),Px(12),Px(36),0)};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var heading=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        titleLabel.Font=new Font("Yu Gothic UI",23*fontFactor,FontStyle.Bold);
        heading.Controls.Add(titleLabel);
        heading.Controls.Add(new Label{Text="PHOTO MOSAIC LAB     /     1.1.2",Dock=DockStyle.Top,
            Height=Px(26),ForeColor=Teal,Font=new Font("Yu Gothic UI",10*fontFactor)});
        row.Controls.Add(heading,0,0);
        homeButton.MinimumSize=new Size(Px(125),Px(42));
        homeButton.FlatAppearance.BorderColor=Color.FromArgb(204,218,220);
        homeButton.Click+=delegate{if(busy==null)Home();};
        row.Controls.Add(homeButton,1,0);header.Controls.Add(row);
        Controls.AddRange(new Control[]{body,header,cancel,bar,info});
        clock.Tick+=delegate{bar.Value=Math.Max(0,Math.Min(100,percent));info.Text=message+"   "+percent+"%     "+elapsed.Elapsed.ToString(@"mm\:ss");};
        cancel.Click+=delegate{if(busy!=null)busy.Cancel();};
        FormClosing+=(s,e)=>{if(busy!=null){busy.Cancel();e.Cancel=true;}};
        FormClosed+=delegate{clock.Dispose();Release();};
        Home();
    }
    void Release(){
        if(preview!=null&&!preview.IsDisposed)preview.Image=null;
        if(first!=null)first.Dispose();
        if(engine!=null)engine.Dispose();
        first=null;engine=null;
    }
    void Page(string title,string hint,bool showMenu=true){
        body.AutoScrollPosition=Point.Empty;
        while(body.Controls.Count>0)body.Controls[0].Dispose();
        body.AllowDrop=false;
        titleLabel.Text=title;homeButton.Visible=showMenu;
        body.AutoScrollMinSize=new Size(Px(875),Px(540));
        info.Text=hint;bar.Value=0;
    }
    T Put<T>(T c,int x,int y,int w,int h) where T:Control{
        c.SetBounds(Px(x),Px(y-105),Px(w),Px(h));body.Controls.Add(c);return c;
    }
    Label LabelAt(string text,int x,int y,int w,int h,int pt=11,Color? color=null){
        return Put(new Label{Text=text,AutoEllipsis=true,ForeColor=color??Ink,Font=new Font("Yu Gothic UI",pt*fontFactor,pt>11?FontStyle.Bold:FontStyle.Regular)},x,y,w,h);
    }
    Button Btn(string text,int x,int y,int w,Action action,bool main=false,int h=42){
        var b=Put(new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=main?Teal:Color.White,ForeColor=main?Color.White:Ink,Cursor=Cursors.Hand},x,y,w,h);
        b.FlatAppearance.BorderColor=main?Teal:Color.FromArgb(204,218,220);
        b.Click+=delegate{try{action();}catch(Exception e){Error(e);}};return b;
    }
    void Error(Exception ex){StudioLog.Write("簡易版",ex);MessageBox.Show(this,ex.Message,"確認してください",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void Home(){
        Release();pool=null;goal=null;roots=null;sample=false;
        Page("写真を組み合わせて、ひとつの作品に。","このパソコンの中で作成・鑑賞します。写真は外部に送信しません。",false);
        string[] titles={"フォトモザイクを作る","無限モザイクを楽しむ","サンプルで体験する","以前の作品を開く","詳細版・従来機能"};
        string[] hints={"手元の写真フォルダと、再現したい画像を選びます。","写真の中へズームすると、次の作品が生まれます。","ANIMAL WORLD  ·  動物写真で始めるならこちら。","保存した配置や探索の続きを開きます。","素材バンク・編集・Web・動画・ゲームなど。"};
        Action[] actions={()=>CreatePage(false),()=>CreatePage(true),Sample,Open,()=>{using(var w=new MainWindow())w.ShowDialog(this);}};
        for(int i=0;i<5;i++){
            Btn(titles[i],36,135+85*i,275,actions[i],i==0,64);
            LabelAt(hints[i],342,154+85*i,490,42);
        }
    }
    void Report(string s,int n){message=s;percent=n;}
    async Task<bool> Run(string title,Action<CancellationToken> job){
        if(busy!=null)return false;
        Report(title,0);var source=busy=new CancellationTokenSource();cancel.Visible=true;homeButton.Enabled=body.Enabled=false;elapsed.Restart();clock.Start();
        try{await Task.Run(()=>job(source.Token));info.Text="完了   "+elapsed.Elapsed.ToString(@"mm\:ss");bar.Value=100;return true;}
        catch(OperationCanceledException){info.Text="中止しました";return false;}
        catch(Exception ex){info.Text="処理できませんでした";Error(ex);return false;}
        finally{clock.Stop();homeButton.Enabled=body.Enabled=true;cancel.Visible=false;busy=null;source.Dispose();}
    }
    ComboBox Combo(int x,int y,int w,params string[] items){
        var c=Put(new ComboBox{FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList},x,y,w,34);
        c.Items.AddRange(items);if(items.Length>0)c.SelectedIndex=0;return c;
    }
    void CreatePage(bool infinite){
        Page(infinite?"無限モザイクを楽しむ":"フォトモザイクを作る","フォルダをここにドロップできます。サブフォルダも自動で調べます。");
        LabelAt("1    素材写真のフォルダ",36,108,350,33,13);
        path=Combo(36,147,505);path.DropDownStyle=ComboBoxStyle.DropDown;
        if(File.Exists(Recent))path.Items.AddRange(File.ReadAllLines(Recent));
        if(path.Items.Count>0)path.SelectedIndex=0;
        Btn("参照…",550,141,108,()=>{
            using(var d=new StudioFolder{SelectedPath=path.Text,Description="素材写真のフォルダを追加"})
                if(d.ShowDialog(this)==DialogResult.OK){path.Text=d.SelectedPath;AddFolders(new[]{path.Text});}
        });
        Btn("パスを追加",670,141,176,()=>AddFolders(new[]{path.Text}));
        path.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;AddFolders(new[]{path.Text});}};
        folders=Put(new ListBox{HorizontalScrollbar=true},36,194,620,70);
        if(sample)folders.Items.Add(DemoLabel);else if(roots!=null)folders.Items.AddRange(roots);
        Btn("選択を外す",670,198,176,()=>{if(folders.SelectedIndex>=0){folders.Items.RemoveAt(folders.SelectedIndex);Analyze();}});
        count=LabelAt(pool==null?"未登録":pool.Count+" 枚",36,258,810,26);
        body.AllowDrop=true;body.DragEnter-=DragIn;body.DragEnter+=DragIn;body.DragDrop-=Dropped;body.DragDrop+=Dropped;
        LabelAt("2    目標画像",36,292,320,34,13);
        Btn("画像を選ぶ…",36,330,155,()=>{
            using(var d=new OpenFileDialog{Filter="画像|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.avif;*.heic|すべて|*.*"})
                if(d.ShowDialog(this)==DialogResult.OK)SetGoal(d.FileName);
        });
        registered=Combo(205,335,405);registered.SelectionChangeCommitted+=delegate{SetGoal(pool[registered.SelectedIndex].Path);};
        Btn("ランダムに選ぶ",624,330,222,()=>SetGoal(pool==null?null:pool[new Random().Next(pool.Count)].Path));
        target=LabelAt("",36,380,805,30);FillPhotos();SetGoal(goal);
        LabelAt("3    仕上がり",36,418,220,36,13);LabelAt("鑑賞モード",280,425,150,30);
        quality=Combo(36,461,230,"高速   20列","標準   40列","高画質   80列","超高画質   100列","超高密度   200列","最大密度   300列","カスタム");
        quality.SelectedIndex=1;
        policy=Combo(280,461,175,"固定","ランダム","多様性","高品質");
        var more=LabelAt("列数",480,425,100,31);
        var correctionLabel=LabelAt("補正 %",601,425,100,31);
        var strategyLabel=LabelAt("候補の選び方",713,425,150,31);
        var strategy=Combo(713,461,144,"QUALITY","STUDIO PRO","高速 16");
        columns=Put(new NumericUpDown{Minimum=4,Maximum=300,Value=40},480,461,91,31);
        tint=Put(new NumericUpDown{Maximum=100,Value=35},601,461,91,31);
        var auto=Put(new CheckBox{Text="縦横比を維持",Checked=true},36,527,165,36);
        var rowLabel=LabelAt("縦",209,531,36,30);
        var rows=Put(new NumericUpDown{Minimum=1,Maximum=600,Value=30},245,528,92,32);
        var use=Combo(355,528,246,"再現性優先","バランス","多様性優先","重複禁止","使用回数制限");
        var cap=Put(new NumericUpDown{Minimum=1,Maximum=160000,Value=300},620,528,130,32);
        var unit=LabelAt("回まで",761,530,98,32);
        Action toggle=()=>{correctionLabel.Visible=strategyLabel.Visible=strategy.Visible=more.Visible=columns.Visible=tint.Visible=quality.SelectedIndex==6;
            auto.Visible=rowLabel.Visible=rows.Visible=quality.SelectedIndex==6;
            rows.Enabled=!auto.Checked;
            cap.Visible=unit.Visible=use.SelectedIndex==4;
            if(quality.SelectedIndex>=0&&quality.SelectedIndex<6)columns.Value=new[]{20,40,80,100,200,300}[quality.SelectedIndex];
        };
        quality.SelectedIndexChanged+=delegate{toggle();};toggle();
        var detail=LabelAt("",36,496,810,26,10,Teal);
        Action describe=()=>{
            bool custom=quality.SelectedIndex==6;
            bool high=policy.Text=="高品質";
            strategy.Enabled=!high;
            int x=(int)columns.Value;
            int y=custom&&!auto.Checked?(int)rows.Value:goalSize.Width>0?Density.Rows(x,goalSize,0):0;
            if(auto.Checked&&y>0&&y<=600&&rows.Value!=y)rows.Value=y;
            detail.Text=(y==0?"目標を選択":x+" × "+y+" ＝ "+((long)x*y).ToString("N0")+" タイル")+"    /    "+policy.Text+"    /    "+(high?"QUALITY 128":custom?strategy.Text:"QUALITY")+"    /    補正 "+(custom?Math.Min(high?35:100,(int)tint.Value):35)+"%";
        };
        refreshGrid=describe;
        columns.ValueChanged+=delegate{describe();};rows.ValueChanged+=delegate{describe();};
        auto.CheckedChanged+=delegate{toggle();describe();};use.SelectedIndexChanged+=delegate{toggle();describe();};
        strategy.SelectedIndexChanged+=delegate{describe();};quality.SelectedIndexChanged+=delegate{describe();};
        policy.SelectedIndexChanged+=delegate{describe();};tint.ValueChanged+=delegate{describe();};describe();
        Btn("モザイクを作成する",36,574,810,()=>{
            if(pool==null||goal==null){info.Text="素材フォルダと目標画像を選択してください。";return;}
            var p=new LiveProject{Goal=goal,Roots=roots,Mode=policy.Text,Sample=sample};
            p.Options.Columns=(int)columns.Value;
            p.Options.Tint=quality.SelectedIndex==6?(int)tint.Value:35;
            if(quality.SelectedIndex==6&&strategy.SelectedIndex==1)p.Options.Policy="STUDIO PRO";
            if(quality.SelectedIndex==6&&strategy.SelectedIndex==2)p.Options.Candidates=16;
            if(p.Mode=="高品質"){p.Options.Policy="QUALITY";p.Options.Candidates=128;p.Options.Tint=Math.Min(35,p.Options.Tint);}
            if(quality.SelectedIndex==6&&!auto.Checked)p.ManualRows=(int)rows.Value;
            if(use.SelectedIndex==1)p.Options.Policy="BALANCED";
            if(use.SelectedIndex==2){p.Options.Policy="STUDIO PRO";p.Options.Diversity=95;}
            if(use.SelectedIndex==3)p.Options.Policy="UNIQUE";
            if(use.SelectedIndex==4)p.Options.Limit=(int)cap.Value;
            if(goalSize.Width>0)Density.Check(p.Options.Columns,Density.Rows(p.Options.Columns,goalSize,p.ManualRows),pool.Count,p.Options);
            Generate(p,infinite);
        },true,54);
    }
    void DragIn(object sender,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;}
    void Dropped(object sender,DragEventArgs e){if(busy==null)AddFolders((string[])e.Data.GetData(DataFormats.FileDrop));}
    void AddFolders(string[] paths){
        foreach(string item in paths){
            var f=item.Trim().Trim('"');
            if(Directory.Exists(f)&&!folders.Items.Contains(f))folders.Items.Add(Path.GetFullPath(f));
        }
        Analyze();
    }
    void FillPhotos(){
        registered.Items.Clear();registered.Text="";
        if(pool!=null)registered.Items.AddRange(pool.Select((q,i)=>(i+1)+"  "+Path.GetFileName(q.Path)).ToArray());
    }
    async void SetGoal(string f){
        int version=++goalVersion;
        goal=f;target.Text=f??"ファイル、登録済みの写真、またはランダムから選択";
        goalSize=Size.Empty;
        var label=target;
        if(f==null)return;
        try{
            var existing=pool==null?null:pool.FirstOrDefault(q=>q.Path==f);
            Size size=existing!=null?existing.Oriented():await Task.Run(()=>{bool hit;return Images.Analyze(f,new Settings(),CancellationToken.None,out hit).Oriented();});
            if(version!=goalVersion||label.IsDisposed)return;
            goalSize=size;
            if(refreshGrid!=null&&!quality.IsDisposed)refreshGrid();
        }catch(Exception ex){if(version==goalVersion&&!label.IsDisposed)label.Text=ex.Message;}
    }
    async void Analyze(){
        pool=null;FillPhotos();
        try{
            sample=folders.Items.Contains(DemoLabel);
            roots=folders.Items.Cast<string>().SelectMany(f=>f==DemoLabel?LiveEngine.Animals():new[]{f}).ToArray();
            sample=sample&&folders.Items.Count==1;
        }catch(Exception e){Error(e);return;}count.Text="未登録";
        if(roots.Length==0)return;
        string[] errors=null;
        if(await Run("素材登録中",ct=>{
            pool=LiveEngine.Scan(roots,ct,(s,n)=>Report("写真分析中   "+s,n),out errors);
        })){
            count.Text=pool.Count+" 枚を登録   /   エラー "+errors.Length+" 件";FillPhotos();
            if(errors.Length>0)MessageBox.Show(this,string.Join("\n",errors.Take(8)),"読み込みエラー（先頭8件）");
            try{if(!Testing){
                var updated=roots.Where(Directory.Exists).Concat(path.Items.Cast<string>()).Distinct().Take(12).ToArray();
                File.WriteAllLines(Recent,updated);path.Items.Clear();path.Items.AddRange(updated);
                if(updated.Length>0)path.SelectedIndex=0;
            }}catch(Exception e){info.Text="履歴を保存できませんでした。"+e.Message;}
        }
    }
    async void Sample(){
        try{
            roots=LiveEngine.Animals();sample=true;goal=roots[0];
            Page("ANIMAL WORLD","ライオンの写真を動物の写真で再現します。");
            if(await LoadPool())Generate(new LiveProject{Goal=goal,Roots=roots,Sample=true},false);
        }catch(Exception e){Error(e);}
    }
    Task<bool> LoadPool(){
        return Run("素材登録中",ct=>{string[] errors;pool=LiveEngine.Scan(roots,ct,(s,n)=>Report("写真分析中   "+s,n),out errors);
            if(sample&&pool.Count==roots.Length)LiveEngine.VerifySample(roots,pool);
            if(sample&&pool.Count!=roots.Length)throw new IOException("動物写真が不足しています。読み込み "+pool.Count+" / "+roots.Length);});
    }

    async void Open(){
        using(var d=new OpenFileDialog{Filter="簡易作品・旧プロジェクト|*.pmlive;*.pml"}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            try{
                LiveProject p;
                if(Path.GetExtension(d.FileName).ToLowerInvariant()==".pml"){
                    var old=Disk.Read<Project>(d.FileName);
                    p=new LiveProject{Goal=old.Target,Roots=old.Files};
                    p.Options.Columns=Math.Min(120,old.Options.Columns);p.Options.Tint=old.Options.Tint;
                    MessageBox.Show(this,"旧版の素材と目標から簡易版で再作成します。従来の設定を使う場合は詳細版で開いてください。");
                }else p=Disk.Read<LiveProject>(d.FileName);
                if(p.Version!="live-1.1")throw new InvalidDataException("未対応の作品です。");
                sample=p.Sample;roots=p.Roots;goal=p.Goal;
                if(roots.Length==1000&&roots.Any(f=>!File.Exists(f))){
                    var paths=LiveEngine.LegacyPaths(p);
                    if(paths!=null){
                        if(MessageBox.Show(this,"旧動物作品です。整理済みの写真は保存済みの縮小画像で代用します。元の作品ファイルはそのままです。開きますか？","旧作品",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                        if(!File.Exists(goal)&&Array.IndexOf(p.Ids,p.GoalId)>=0)goal=p.Goal=paths[Array.IndexOf(p.Ids,p.GoalId)];
                        roots=paths;sample=false;
                        if(await LoadPool()){LiveEngine.Remap(p,paths,pool);Generate(p,false);}
                        return;
                    }
                }
                if(sample&&(!File.Exists(goal)||roots.Any(f=>!File.Exists(f)))){
                    roots=p.Roots=LiveEngine.Animals();
                    if(!File.Exists(goal))goal=p.Goal=roots.First(f=>Path.GetFileName(f)==Path.GetFileName(goal));
                }
                if(await LoadPool())Generate(p,false);
            }catch(Exception ex){Error(ex);}
        }
    }
    async void Generate(LiveProject p,bool infinite){
        Release();
        bool resuming=p.Visits.Count>0;
        if(!await Run("検索索引を準備中",ct=>{
            engine=new LiveEngine(p,pool,ct);
            LiveMap old=resuming?p.Visits[p.Current].Map:null;
            first=engine.Prepare(old==null?-1:old.Target,old==null?(p.Mode=="ランダム"?new Random().Next():p.Options.Seed):old.Seed,null,ct,null,old,n=>Report("モザイク生成中",n));
            if(old==null)p.Visits.Add(new Visit{Map=first.Map});
            engine.TrimHistory();
        })){Release();return;}
        Page(resuming?"作品を開きました":"フォトモザイクが完成しました！","写真をダブルクリックすると、そこから次のモザイクを作れます。");
        preview=Put(new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Ink},36,120,545,414);
        dimensions=LabelAt(pool.Count+" 枚  /  "+first.Map.X+" × "+first.Map.Y+" タイル",36,544,540,34);
        Btn("作品を鑑賞する",604,125,250,()=>View(false),true,54);
        Btn("無限ズームを開始する",604,194,250,()=>View(true));
        Btn("画像を保存する",604,251,250,()=>Export(this,first.Map));
        Btn("作品と履歴を保存する",604,308,250,()=>Save(this));
        Btn("別の設定で作り直す",604,365,250,()=>{
            Release();CreatePage(false);
        });
        Btn("素材の利用状況",604,424,250,()=>ShowUsage());
        LabelAt("画像保存は配置を維持します。分割数を増やすには作り直してください。",605,482,245,95);
        preview.Image=first.Preview;
        if(sample&&!resuming){
            var picture=preview;var image=first.Preview;int rows=first.Map.Y;
            var anim=new System.Windows.Forms.Timer{Interval=45};int n=0;
            PaintEventHandler cover=(s,a)=>{
                float scale=Math.Min((float)picture.Width/image.Width,(float)picture.Height/image.Height);
                int width=(int)(scale*image.Width),height=(int)(scale*image.Height);
                int x=(picture.Width-width)/2,y=(picture.Height-height)/2;
                using(var ink=new SolidBrush(Ink)){
                    int row=n*rows/24;
                    int top=y+height*row/rows;
                    a.Graphics.FillRectangle(ink,x,top,width,y+height-top);
                }
            };
            picture.Paint+=cover;
            anim.Tick+=delegate{if(++n>=24||picture.IsDisposed||first==null||first.Preview!=image){anim.Dispose();picture.Paint-=cover;}if(!picture.IsDisposed)picture.Invalidate();};anim.Start();
        }
        if(infinite||resuming)View(infinite);
    }
    async void ShowUsage(){
        string summary=Density.Usage(first.Map,pool);
        try{
            long bytes=await Task.Run(()=>Directory.EnumerateFiles(LiveEngine.Home,"*",SearchOption.AllDirectories).Sum(f=>new FileInfo(f).Length));
            if(!IsDisposed)MessageBox.Show(this,summary+"\n\n簡易版の保存領域 "+(bytes>>20)+" MiB（目安 512 MiB）"+
                (bytes>512L*1048576?"\n目安を超えています。使用していない分析キャッシュを確認してください。":""),"素材の利用状況");
        }catch(Exception ex){if(!IsDisposed)Error(ex);}
    }
    void View(bool start){
        using(var v=new LiveView(engine,first,start)){
            v.SavePicture=m=>Export(v,m);v.SaveProject=()=>Save(v);
            #if LAB8
            if(Exercise!=null)v.Shown+=delegate{Exercise(v);};
            #endif
            try{
                v.ShowDialog(this);
                var current=v.TakeFrame();
                var previous=first;
                first=current;
                preview.Image=current.Preview;
                previous.Dispose();
                dimensions.Text=pool.Count+" 枚  /  "+first.Map.X+" × "+first.Map.Y+" タイル";
            }catch(Exception ex){v.Log("鑑賞終了・完成画面への復帰",ex);throw;}
        }
    }
    void Save(Form owner){
        using(var d=new SaveFileDialog{Filter="簡易作品|*.pmlive",FileName="作品-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")}){
            if(d.ShowDialog(owner)!=DialogResult.OK)return;
            try{Disk.Save(d.FileName,engine.P,CancellationToken.None);MessageBox.Show(owner,"作品を保存しました。元写真も保持してください。");}
            catch(Exception ex){Error(ex);}
        }
    }
    void Export(Form owner,LiveMap m){using(var dialog=new StudioExport(engine,m))dialog.ShowDialog(owner);}
}
class StudioExport:Form {
    readonly LiveEngine engine;
    readonly LiveMap map;
    readonly ComboBox pixels=new ComboBox{Width=120,Text="128"};
    readonly ComboBox format=new ComboBox{Width=229,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly Label summary=new Label{Width=500,Height=170};
    readonly Button save=new Button{Text="保存先を選ぶ",Width=173,Height=40};
    readonly Button cancel=new Button{Text="鑑賞を続ける",Width=158,Height=40};
    readonly FlowLayoutPanel box=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20)};
    CancellationTokenSource cts;
    int w,h,px;
    long bytes;
    public StudioExport(LiveEngine e,LiveMap m){
        engine=e;map=m;Text="完成画像の保存";ClientSize=new Size(567,365);StartPosition=FormStartPosition.CenterParent;Font=new Font("Yu Gothic UI",11);
        pixels.Items.AddRange(new object[]{"16","32","48","64","128","256","512"});
        format.Items.AddRange(new object[]{"PNG","JPEG","詳細  /  分割 PNG"});format.SelectedIndex=0;
        Controls.Add(box);box.Controls.AddRange(new Control[]{new Label{Text="1 枚の辺 (px)",AutoSize=true},pixels,format,summary,save,cancel});
        pixels.TextChanged+=delegate{Estimate();};format.SelectedIndexChanged+=delegate{Estimate();};
        save.Click+=delegate{WriteImage();};cancel.Click+=delegate{Close();};
        FormClosing+=(s,a)=>{if(cts!=null){cts.Cancel();a.Cancel=true;}};
        Estimate();
    }
    void Estimate(){
        save.Enabled=false;
        if(!int.TryParse(pixels.Text,out px)||px<8||px>2048){summary.Text="8～2048 px の整数を入力してください。";return;}
        w=map.X*px;h=map.Y*px;bytes=Pyramid7.Estimate(w,h);
        bool split=format.SelectedIndex==2;
        bool ok=split||Density.Single(w,h);
        summary.Text=map.X+" 列 × "+map.Y+" 行"+string.Format("\n{0:N0} × {1:N0} px   /   {2:N0} 画素   /   {3:N0} タイル\n必要メモリ目安 {4:N0} MiB   非圧縮容量{5:N1} MiB\n元写真の解像度を超えると、細部は増えません。\n{6}",w,h,bytes/4,map.Tiles.Length,128+(split?48:bytes*3/1048576),bytes/1048576d,ok?"同名ファイルには保存できません。":"大きすぎます。分割 PNG を選択してください。");
        save.Enabled=ok;
    }
    async void WriteImage(){
        string path;bool split=format.SelectedIndex==2,jpg=format.SelectedIndex==1;
        try{
            string name="Mosaic-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            if(split){
                using(var d=new StudioFolder{Description="分割 PNG 用フォルダの作成先"}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;path=Path.Combine(d.SelectedPath,name);
                }
            }else using(var d=new SaveFileDialog{Filter=jpg?"JPEG|*.jpg":"PNG|*.png",FileName=name}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;path=d.FileName;
                if(!string.Equals(Path.GetExtension(path),jpg?".jpg":".png",StringComparison.OrdinalIgnoreCase))
                    throw new IOException("選択した形式と同じ拡張子を指定してください。");
            }
            if(File.Exists(path)||Directory.Exists(path))throw new IOException("別の名前で保存してください。");
            string root=Path.GetPathRoot(path);
            if(root.Length==3&&new DriveInfo(root).AvailableFreeSpace<bytes+16777216)throw new IOException("保存先の空き容量が不足しています。");
            save.Enabled=format.Enabled=pixels.Enabled=false;cancel.Text="中止";cts=new CancellationTokenSource();
            summary.Text="画像を描画しています…";
            IProgress<int> progress=new Progress<int>(n=>{if(cts!=null)summary.Text="画像を保存中   "+n+"%";});
            await Task.Run(()=>engine.Export(map,px,path,split,jpg,cts.Token,progress.Report));
            long len=split?Directory.GetFiles(path).Sum(f=>new FileInfo(f).Length):new FileInfo(path).Length;
            summary.Text="画像を保存しました！\n"+path+"\n"+w+" × "+h+" px     "+len.ToString("N0")+" バイト";
            box.Controls.Remove(save);box.Controls.Remove(cancel);
            foreach(string item in new[]{split?"分割画像を開く":"画像を開く","保存先を開く"}){
                var b=new Button{Text=item,Width=154,Height=40};
                b.Click+=delegate{try{Process.Start(item.StartsWith("保存先")?Path.GetDirectoryName(path):path);}catch(Exception ex){MessageBox.Show(ex.Message);}};box.Controls.Add(b);
            }
            box.Controls.Add(cancel);
        }catch(OperationCanceledException){Estimate();Text="保存を中止しました";}
        catch(Exception e){Estimate();MessageBox.Show(this,e.Message);}
        finally{if(cts!=null){cts.Dispose();cts=null;}cancel.Text="鑑賞を続ける";format.Enabled=pixels.Enabled=save.Parent!=null;}
    }
}