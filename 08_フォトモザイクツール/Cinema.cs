using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;



partial class MainWindow {
    internal static void OpenCinema(Form owner,PhotoBank bank=null,BankWorld world=null,string path=null){
        try{using(var f=new Cinema(bank,world,path))f.ShowDialog(owner);}catch(Exception ex){MessageBox.Show(ex.Message,"CINEMA STUDIO");}
    }
    internal sealed partial class Cinema:Form {
        public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhotoMosaicLab","Cinema8");
        class Ticket {
            public string Folder,Encoder,Status,WorldTitle,Error;
            public Movie Film;
            internal bool Play9;
            public override string ToString(){return Status+"  /  "+WorldTitle+"  /  "+Film+"   "+Film.Fps+"fps";}
        }
        PhotoBank db;FilmWorld world;Movie film=new Movie();
        bool own,loading,working,playing,previewing,pending;
        int revision;
        readonly TabControl tabs=new TabControl{Dock=DockStyle.Right,Width=488};
        readonly PictureBox display=new PictureBox{Dock=DockStyle.Fill,BackColor=Color.FromArgb(12,20,28),SizeMode=PictureBoxSizeMode.Zoom};
        readonly TrackBar cursor=new TrackBar{Dock=DockStyle.Bottom,Height=34,AutoSize=false,TickStyle=TickStyle.None,Maximum=10000};
        readonly Label status=LabelOf("準備中"),time=LabelOf("0.00 秒"),origin=LabelOf(""),estimate=LabelOf("");
        readonly ProgressBar bar=new ProgressBar{Width=170,Height=20,Margin=new Padding(4,8,4,4)};
        readonly ListView line=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
        readonly ListBox jobs=new ListBox{Width=428,Height=148,HorizontalScrollbar=true},projects=new ListBox{Width=430,Height=100,HorizontalScrollbar=true};
        readonly TextBox name=Box(),ff=Box(),audio=Box(),title=Box(),end=Box(),credits=Box(),pyramid=Box(),pathBox=Box();
        readonly TextBox debug=new TextBox{Width=427,Height=250,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
        readonly ComboBox worlds=Drop(),source=Drop(),dest=Drop(),preset=Drop(Movie.Styles),mode=Drop(Movie.Modes),route=Drop(Movie.Routes),curve=Drop("滑らか","等速","余韻"),loop=Drop("通常","往復","循環","クロスフェード"),
          scale=Drop("HD","Full HD","WQHD","4K UHD","縦 Full HD","縦 4K","正方形","任意"),fps=Drop("24","30","60"),quality=Drop("高速","標準","高画質","精細");
        readonly NumericUpDown width=Num(128,3840,1920),height=Num(128,3840,1080),seconds=Num(1,3600,30),seed=Num(0,int.MaxValue,42),rate=Num(0,200000,0),segment=Num(1,60,5),budget=Num(512,8192,2048),
          speed=Real(.05m,25,1),length=Real(.01m,3600,4),hold=Real(0,3600,0),angle=Real(-3600,3600,0),panX=Real(-100,100,.5m),panY=Real(-100,100,.5m),zoom=Real(.01m,10000,1),fade=Real(.02m,.94m,.42m),
          volume=Num(0,200,70),start=Real(0,36000,0),finish=Real(0,36000,0),fadeIn=Real(0,3600,1),fadeOut=Real(0,3600,2),size=Num(1,20,5),pos=Num(0,100,80),show=Real(.1m,3600,3),crf=Num(0,45,19);
        readonly CheckBox reverse=Flag("逆方向に接続"),repeat=Flag("音声を反復"),musicOK=Flag("音源の使用権を確認済み"),names=Flag("作品名を表示"),publish=Flag("公開用（許可を照合）"),hardware=Flag("NVENC 優先 / CPU 代替");
        readonly Stack<Movie> undo=new Stack<Movie>(),redo=new Stack<Movie>();
        readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=42};
        readonly Stopwatch clock=new Stopwatch();
        FilmRenderer preview;FilmJob active;CancellationTokenSource stop;
        double playhead;
        static TextBox Box(){return new TextBox{Width=306};}
        static CheckBox Flag(string s){return new CheckBox{AutoSize=true,Text=s,Margin=new Padding(6,7,0,0)};}
        static ComboBox Drop(params string[] data){var c=new ComboBox{Width=188,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=360,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=22};
            c.DrawItem+=(s,e)=>{
                e.DrawBackground();if(e.Index>=0&&e.Index<c.Items.Count)TextRenderer.DrawText(e.Graphics,c.GetItemText(c.Items[e.Index]),e.Font,e.Bounds,e.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
            c.Items.AddRange(data);if(data.Length>0)c.SelectedIndex=0;return c;}
        static NumericUpDown Real(decimal a,decimal b,decimal v){return new NumericUpDown{Minimum=a,Maximum=b,Value=v,Width=86,DecimalPlaces=3,Increment=.05m};}
        static void Set(NumericUpDown n,double value){n.Value=Math.Min(n.Maximum,Math.Max(n.Minimum,(decimal)value));}
        static string Id(ComboBox c){var a=c.SelectedItem as FilmWorld.Item;if(a==null)throw new IOException("作品を選択してください。");return a.id;}
        static Label L(string s){return LabelOf(s);}
        Button B(string s,Action action,bool primary=false){return Btn(s,()=>Guard6(action),primary);}
        static FlowLayoutPanel Row(params Control[] list){var p=Strip(paper,42);p.Controls.AddRange(list);p.WrapContents=false;p.AutoScroll=true;return p;}
        FlowLayoutPanel page;
        void Page(string text){
            var tab=new TabPage(text);tabs.TabPages.Add(tab);
            page=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,BackColor=Color.White,Padding=new Padding(9)};
            tab.Controls.Add(page);
        }
        void R(params Control[] c){var row=Row(c);row.Dock=DockStyle.None;row.Width=439;row.Margin=new Padding(0,1,0,1);page.Controls.Add(row);}
        void H(string s){var l=L(s);l.ForeColor=accent;l.Font=new Font("Yu Gothic UI",11,FontStyle.Bold);page.Controls.Add(l);}
        static readonly int[,] dimensions={{1280,720},{1920,1080},{2560,1440},{3840,2160},{1080,1920},{2160,3840},{1080,1080}};
        public Cinema(PhotoBank bank,BankWorld initial,string path,bool demo=false){
            db=bank;Directory.CreateDirectory(Home);Text="PHOTO MOSAIC LAB    /    CINEMA STUDIO    1.0.0";
            Font=new Font("Yu Gothic UI",10);BackColor=paper;ForeColor=ink;ClientSize=new Size(1320,850);MinimumSize=new Size(1080,720);StartPosition=FormStartPosition.CenterScreen;
            var brand=L("CINEMA   /   08");brand.Font=new Font("Segoe UI",14,FontStyle.Bold);brand.ForeColor=Color.Turquoise;origin.ForeColor=Color.White;name.Width=210;
            var top=Row(brand,name,B("新規",()=>NewFilm()),B("保存",Save,true),B("複製",()=>{film.Id=Guid.NewGuid().ToString("N");name.Text+=" コピー";Save();}),origin);
            top.Height=50;top.BackColor=ink;
            var bottom=Row(bar,status);bottom.Dock=DockStyle.Bottom;
            var left=new Panel{Dock=DockStyle.Fill};var cut=new Panel{Dock=DockStyle.Bottom,Height=237};
            foreach(var c in new[]{"区間","開始秒","作品","次作品","タイル","速度","回転 °","静止秒"})line.Columns.Add(c,c.Contains("作品")?145:68);
            var actions=Row(B("▶ 再生 / 停止",Play,true),B("先頭",()=>Seek(0)),time,B("元に戻す",()=>History(false)),B("やり直す",()=>History(true)),B("静止画",Still));
            cut.Controls.AddRange(new Control[]{line,actions});left.Controls.AddRange(new Control[]{display,cursor,cut});
            Controls.AddRange(new Control[]{left,tabs,bottom,top});
            Page("作成");H("01   世界とプロジェクト");
            R(worlds,B("世界を開く",()=>OpenSelected()),B("Web から",OpenFolder));
            R(B("同梱サンプル",()=>OpenPath(Sample())),B("経路 JSON 読込",Import),B("一覧更新",RefreshFiles));
            page.Controls.Add(projects);R(B("動画設定・経路をバックアップ",Backup9));R(B("選択したプロジェクトを開く",Restore,true),B("保存履歴から復旧",Recover));
            H("02   動画を設計");R(L("プリセット"),preset,B("反映",Preset));
            R(L("鑑賞"),mode,L("秒"),seconds);R(L("経路"),route,L("シード"),seed);
            R(L("ループ"),loop,L("補間"),curve);curve.Width=100;
            R(L("開始作品"),source,B("経路を作成",Auto,true));
            R(L("画質"),quality,B("動画出力へ",()=>tabs.SelectedIndex=3,true));
            var hint=L("経路作成後はタイムラインで調整できます。\r\n経路・鑑賞モードを変えたら経路を作成し直してください。");page.Controls.Add(hint);
            Page("演出");H("DIRECTOR    /    区間を選択して編集");
            R(L("次作品"),dest,reverse);R(B("末尾へ追加",Add,true),B("全景を挿入",Overview),B("削除",Remove),B("↑",()=>Move8(-1)),B("↓",()=>Move8(1)));
            H("中間キーフレーム");R(L("中心 X"),panX,L("Y"),panY,L("倍率"),zoom);
            R(L("回転 °"),angle,L("速度"),speed);R(L("長さ / 時刻 秒"),length,L("静止 秒"),hold);
            R(L("移行フェード比"),fade,B("区間に適用",ApplyShot,true));
            var note=L("区間長は速度と静止を含む重みです。全体を指定秒数に合わせます。\r\n座標は画像左上 (0,0)、中央 (0.5,0.5)。記録時は各点を編集します。");note.MaximumSize=new Size(425,90);page.Controls.Add(note);
            H("高精細画像");R(pyramid,B("目録選択",()=>Pick(pyramid,"ピラミッド|pyramid.json")));
            R(B("分割画像を自動選択",Pyramid9));R(B("分割指定を解除",()=>{pyramid.Clear();RefreshView();}),B("プレビュー更新",RefreshView));
            Page("音声・字幕");R(B("音声付き試写を生成（最長5秒）",()=>{Enqueue(true,true);((Ticket)jobs.SelectedItem).Play9=true;StartJobs();},true));H("BGM   /   空欄で無音");R(audio,B("選択",()=>Pick(audio,"音声|*.wav;*.mp3;*.m4a;*.aac")));
            R(B("無音",()=>audio.Clear()),musicOK);R(L("音量 %"),volume,repeat);R(L("開始秒"),start,L("終了秒 0=末尾"),finish);
            R(L("フェード入"),fadeIn,L("出"),fadeOut);
            H("字幕・権利");R(L("開始"),title);R(L("終了"),end);R(names,L("表示秒"),show);
            R(L("文字高 %"),size,L("縦位置 %"),pos);R(L("クレジット"),credits);
            R(B("設定を反映",RefreshView,true));
            Page("出力");H("MP4   /   H.264  ·  AAC");R(L("解像度"),scale,L("FPS"),fps);fps.Width=82;
            R(L("幅"),width,L("高さ"),height,L("秒は作成タブ"));
            R(L("CRF"),crf,L("kbps（0でCRF）"),rate);R(L("区間秒"),segment,L("予算 MiB"),budget);
            R(hardware,publish);R(B("動画環境の確認・設定保存",Inspect9));R(ff,B("FFmpeg",()=>Pick(ff,"FFmpeg|ffmpeg.exe")));
            R(pathBox,B("保存先",()=>{using(var d=new FolderBrowserDialog())if(d.ShowDialog(this)==DialogResult.OK)pathBox.Text=d.SelectedPath;}));
            estimate.MaximumSize=new Size(425,140);page.Controls.Add(estimate);
            R(B("容量を推定",Estimate),B("低解像度テスト",()=>Enqueue(true,false)),B("5秒試験",()=>Enqueue(true,true)));
            R(B("予約に追加",()=>Enqueue(false,false)),B("予約して生成開始",()=>{Enqueue(false,false);StartJobs();},true));
            var privacy=L("既定は個人用。公開用はバンクの許可を照合します。\r\n作業フォルダにはパス情報があります。共有対象は完成MP4と\r\n確認したクレジットのみです。外部公開は行いません。");page.Controls.Add(privacy);
            Page("ジョブ");H("RENDER QUEUE   /   DEBUG LAB");page.Controls.Add(jobs);
            R(B("待機分を開始",StartJobs,true),B("一時停止・再開",()=>{if(active!=null)active.Pause=!active.Pause;}),B("中断",()=>{if(stop!=null)stop.Cancel();}));
            R(B("選択を再試行",Retry),B("完成動画を再生",()=>OpenResult(false)),B("作業場所",()=>OpenResult(true)));
            page.Controls.Add(debug);R(B("計測記録を表示",Stats),B("一覧を更新",RefreshFiles));
            ff.Text=Encoder9();pathBox.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"PhotoMosaicLab");
            scale.SelectedIndexChanged+=(s,e)=>{int i=scale.SelectedIndex;if(!loading&&i>=0&&i<7){width.Value=dimensions[i,0];height.Value=dimensions[i,1];}};
            quality.SelectedIndexChanged+=(s,e)=>{if(!loading)crf.Value=new[]{26,21,18,15}[quality.SelectedIndex];};
            audio.TextChanged+=(s,e)=>{if(!loading)musicOK.Checked=false;};
            tabs.SelectedIndexChanged+=(s,e)=>{if(tabs.SelectedIndex==3&&world!=null)Guard6(Estimate);};
            cursor.Scroll+=(s,e)=>Seek(cursor.Value/10000d);
            tick.Tick+=(s,e)=>{double u=playhead+clock.Elapsed.TotalSeconds/(double)seconds.Value;if(u>=1)StopPlay();Position8(Math.Min(u,1));};
            line.SelectedIndexChanged+=(s,e)=>{if(!loading&&Index>=0)Guard6(Selected);};
            line.DoubleClick+=(s,e)=>tabs.SelectedIndex=1;
            Shown+=async(s,e)=>{
                try{
                    if(db==null&&!demo){own=true;db=await Task.Run(()=>new PhotoBank(PhotoBank.DefaultRoot));}
                    if(db!=null)foreach(var w in BankWorld.List(db).Where(w=>w.Count==w.Ready&&w.Summary!=null))worlds.Items.Add(w);
                    if(worlds.Items.Count>0)worlds.SelectedIndex=0;RefreshFiles();
                    if(initial!=null)await OpenWorld(initial,null);else if(path!=null||File.Exists(Path.Combine(Sample(),"manifest.json")))await OpenWorld(null,path??Sample());else status.Text="素材バンクまたは Web フォルダから世界を開いてください。";
                }catch(Exception ex){status.Text=ex.Message;}
            };
            FormClosing+=(s,e)=>{StopPlay();if(working||previewing||loading){if(stop!=null)stop.Cancel();e.Cancel=true;status.Text="処理が止まったら閉じてください。";}};
            FormClosed+=(s,e)=>{if(preview!=null)preview.Dispose();if(display.Image!=null)display.Image.Dispose();tick.Dispose();if(own&&db!=null)db.Dispose();};
        }
        static string Sample(){return Path.Combine(Application.StartupPath,"photo13");}
        void Pick(TextBox box,string filter){using(var d=new OpenFileDialog{Filter=filter})if(d.ShowDialog(this)==DialogResult.OK)box.Text=d.FileName;}
        async void OpenPath(string path){await OpenWorld(null,path);}
        async void OpenSelected(){var w=worlds.SelectedItem as BankWorld;if(w!=null)await OpenWorld(w,null);else status.Text="完成した世界がありません。同梱サンプルまたは Web から開いてください。";}
        void OpenFolder(){using(var d=new FolderBrowserDialog{Description="manifest.json があるフォルダ"})if(d.ShowDialog(this)==DialogResult.OK)OpenPath(d.SelectedPath);}
        async Task OpenWorld(BankWorld w,string path,Movie restore=null){
            if(loading||working)return;
            StopPlay();loading=true;status.Text="作品と配置を確認しています…";tabs.Enabled=false;
            try{
                while(previewing)await Task.Delay(30);
                var loaded=await Task.Run(()=>new FilmWorld(w==null?path:w.Folder,db,w));
                if(restore!=null)loaded.Check(restore);
                world=loaded;origin.Text=world.Title+"    "+world.Works.Count+" 作品";
                foreach(var c in new[]{source,dest}){c.Items.Clear();c.Items.AddRange(world.Data.works.ToArray());c.SelectedItem=world.Works[world.Data.start];}
                undo.Clear();redo.Clear();loading=false;
                if(w!=null)worlds.SelectedItem=worlds.Items.Cast<BankWorld>().FirstOrDefault(v=>v.Id==w.Id);
                if(restore==null)NewFilm();else{film=restore;DisplaySettings();}
                status.Text="準備完了";
            }catch(Exception ex){status.Text=ex.Message;}
            finally{loading=false;tabs.Enabled=true;}
        }

        void Ready(){if(working||loading||world==null)throw new Exception("処理中または世界未選択です。");}
        void NewFilm(){Ready();film=new Movie();film.Bind(world);film.Auto(world,world.Data.start);undo.Clear();redo.Clear();DisplaySettings();}
        void Pull(){
            Ready();var p=film;
            p.Name=name.Text;p.Width=(int)width.Value;p.Height=(int)height.Value;p.Fps=int.Parse(fps.Text);p.Seconds=(int)seconds.Value;p.Seed=(int)seed.Value;
            p.Style=preset.Text;p.Mode=mode.Text;p.Route=route.Text;p.Curve=curve.Text;p.Loop=loop.Text;
            p.Crf=(int)crf.Value;p.Kbps=(int)rate.Value;p.Segment=(int)segment.Value;p.Memory=(int)budget.Value;
            p.Preset=new[]{"ultrafast","veryfast","fast","medium"}[quality.SelectedIndex];
            p.Title=title.Text;p.End=end.Text;p.Credits=credits.Text;p.Names=names.Checked;p.TextSeconds=(double)show.Value;p.FontSize=(double)size.Value;p.Position=(double)pos.Value;
            p.Audio=audio.Text;p.AudioOK=musicOK.Checked;p.In=(double)start.Value;p.Out=(double)finish.Value;p.Volume=(double)volume.Value;p.FadeIn=(double)fadeIn.Value;p.FadeOut=(double)fadeOut.Value;p.Repeat=repeat.Checked;
            p.Public=publish.Checked;p.Hardware=hardware.Checked;p.Pyramid=pyramid.Text;
        }
        void DisplaySettings(){
            loading=true;var p=film;
            try{
                name.Text=p.Name;Set(width,p.Width);Set(height,p.Height);fps.SelectedItem=p.Fps.ToString();Set(seconds,p.Seconds);Set(seed,p.Seed);
                scale.SelectedIndex=7;for(int i=0;i<7;i++)if(dimensions[i,0]==p.Width&&dimensions[i,1]==p.Height)scale.SelectedIndex=i;
                preset.SelectedItem=p.Style;mode.SelectedItem=p.Mode;route.SelectedItem=p.Route;curve.SelectedItem=p.Curve;loop.SelectedItem=p.Loop;
                Set(crf,p.Crf);Set(rate,p.Kbps);Set(segment,p.Segment);Set(budget,p.Memory);quality.SelectedIndex=Array.IndexOf(new[]{"ultrafast","veryfast","fast","medium"},p.Preset);
                title.Text=p.Title;end.Text=p.End;credits.Text=p.Credits;names.Checked=p.Names;Set(show,p.TextSeconds);Set(size,p.FontSize);Set(pos,p.Position);
                audio.Text=p.Audio;musicOK.Checked=p.AudioOK;Set(start,p.In);Set(finish,p.Out);Set(volume,p.Volume);Set(fadeIn,p.FadeIn);Set(fadeOut,p.FadeOut);repeat.Checked=p.Repeat;
                publish.Checked=p.Public;hardware.Checked=p.Hardware;pyramid.Text=p.Pyramid;
                if(p.Shots.Count>0)source.SelectedItem=world.Works[p.Shots[0].From];
            }finally{loading=false;}
            Rebuild();
        }
        void Edit8(Action<Movie> action){
            Pull();var change=film.Copy();action(change);world.Check(change);
            undo.Push(film);redo.Clear();film=change;DisplaySettings();
        }
        void History(bool forward){
            Ready();var a=forward?redo:undo;if(a.Count==0)return;
            (forward?undo:redo).Push(film);film=a.Pop();DisplaySettings();
        }
        void Preset(){
            Ready();loop.SelectedIndex=0;
            switch(preset.SelectedIndex){
                case 1:case 4:
                    string k=Id(source);Edit8(p=>{p.Track.Clear();p.Shots=new List<Shot>{new Shot{From=k,To=k,Length=1}};});tabs.SelectedIndex=1;return;
                case 2:Import();return;
                case 3:loop.SelectedIndex=1;mode.SelectedItem="BOOMERANG";break;
                case 5:scale.SelectedIndex=4;mode.SelectedItem="SPEED";seconds.Value=30;break;
                case 6:mode.SelectedItem="RELAX";loop.SelectedIndex=3;break;
                case 7:route.SelectedItem="DISCOVERY";mode.SelectedItem="DISCOVERY";break;
                default:mode.SelectedItem="STANDARD";break;
            }
            Auto();
        }
        void Auto(){Edit8(p=>p.Auto(world,Id(source)));}
        void Import(){
            Ready();using(var d=new OpenFileDialog{Filter="CINEMA 経路|*.json"}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;var data=Disk.Read<RouteFile>(d.FileName);
                if(data.start!=world.Data.start||(data.stamp??"")!=(world.Data.movieStamp??"")||data.keys==null||data.keys.Count<2||data.keys.Count>36000)throw new IOException("記録に対応するWeb出力フォルダを開いてください。");
                if(string.IsNullOrEmpty(data.stamp)&&MessageBox.Show(this,"旧Webデータには版情報がないため開始点と作品IDのみ照合します。記録した世界であることを確認しましたか？","旧形式",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                for(int i=1;i<data.keys.Count;i++)if(data.keys[i].t<data.keys[i-1].t)throw new IOException("時刻が不正です。");
                Edit8(p=>{p.Shots.Clear();p.Style="REPLAY MOVIE";p.Mode="FREE CAMERA";p.Loop="通常";p.Track=data.keys;p.Seconds=Math.Max(1,Math.Min(3600,(int)Math.Round(data.keys.Last().t)));});
                tabs.SelectedIndex=1;
            }
        }
        int Index{get{return line.SelectedIndices.Count==0?-1:line.SelectedIndices[0];}}
        void Rebuild(){
            loading=true;line.BeginUpdate();line.Items.Clear();
            try{
                double t=0,total=film.Shots.Sum(s=>s.Span());
                foreach(var s in film.Shots){
                    line.Items.Add(new ListViewItem(new[]{(line.Items.Count+1).ToString(),(t*film.Seconds/total).ToString("F2"),world.Works[s.From].name,(s.Reverse?"← ":"")+world.Works[s.To].name,s.Tile<0?"全景":s.Tile.ToString(),s.Speed.ToString("F2"),s.Angle.ToString("F1"),s.Hold.ToString("F1")}));
                    t+=s.Span();
                }
                foreach(var key in film.Track)line.Items.Add(new ListViewItem(new[]{(line.Items.Count+1).ToString(),key.t.ToString("F2"),world.Works[key.id].name,key.action,key.tile.ToString(),"", (key.r*180/Math.PI).ToString("F1")}));
            }finally{line.EndUpdate();loading=false;}
            revision++;if(line.Items.Count>0)line.Items[0].Selected=true;
            Seek(0);
        }
        void Selected(){
            int i=Index;if(i<0)return;
            if(film.Track.Count>0){
                var k=film.Track[i];length.Minimum=0;Set(length,k.t);Set(panX,k.x);Set(panY,k.y);Set(zoom,k.z);Set(angle,k.r*180/Math.PI);Seek(k.t/Math.Max(.001,film.Track.Last().t));
            }else{
                var s=film.Shots[i];length.Minimum=.01m;Set(length,s.Length);Set(hold,s.Hold);Set(panX,s.X);Set(panY,s.Y);Set(angle,s.Angle);Set(zoom,s.Zoom);Set(speed,s.Speed);Set(fade,s.Fade);
                Seek(film.Shots.Take(i).Sum(x=>x.Span())/film.Shots.Sum(x=>x.Span())/(film.Loop=="往復"||film.Mode=="BOOMERANG"?2:1));
            }
        }
        void ApplyShot(){
            int i=Index;if(i<0)return;
            Edit8(p=>{
                if(p.Track.Count>0){
                    var k=p.Track[i];k.t=(double)length.Value;k.x=(double)panX.Value;k.y=(double)panY.Value;k.z=(double)zoom.Value;k.r=(double)angle.Value*Math.PI/180;
                    if(i>0&&p.Track[i-1].t>k.t||i+1<p.Track.Count&&p.Track[i+1].t<k.t)throw new IOException("前後の時刻を確認してください。");
                }else{
                    var s=p.Shots[i];s.Length=(double)length.Value;s.Hold=(double)hold.Value;s.Speed=(double)speed.Value;s.Fade=(double)fade.Value;
                    s.Angle=(double)angle.Value;s.Zoom=(double)zoom.Value;s.X=(double)panX.Value;s.Y=(double)panY.Value;
                }
            });
            line.SelectedItems.Clear();line.Items[i].Selected=true;line.Items[i].EnsureVisible();
        }
        void Connect(List<Shot> list,string from,string to,bool back){
            if(from==to)return;
            var path=back?world.PathTo(to,from):world.PathTo(from,to);
            if(back){path.Insert(0,to);path.RemoveAt(path.Count-1);path.Reverse();}
            foreach(string target in path){list.Add(world.Link(from,target,back));from=target;}
        }
        void Add(){Edit8(p=>{if(p.Track.Count>0)throw new IOException("DIRECTOR を反映してください。");Connect(p.Shots,p.Shots.Last().To,Id(dest),reverse.Checked);});}
        void Overview(){int j=Index;Edit8(p=>{if(p.Shots.Count==0)throw new IOException("DIRECTOR を反映してください。");var i=j<0?p.Shots.Count:j;string id=i==p.Shots.Count?p.Shots.Last().To:p.Shots[i].From;p.Shots.Insert(i,new Shot{From=id,To=id,Length=1});});}
        void Remove(){Move8(0);}
        void Move8(int delta){
            int i=Index;if(i<0)return;
            Edit8(p=>{
                if(p.Track.Count>0){if(delta!=0||p.Track.Count<3)throw new IOException("記録点は時刻順です。");p.Track.RemoveAt(i);return;}
                int j=i+delta;if(j<0||j>=p.Shots.Count)return;
                string first=p.Shots[0].From;var entry=p.Shots[i];p.Shots.RemoveAt(i);if(delta!=0)p.Shots.Insert(j,entry);
                var list=new List<Shot>();foreach(var s in p.Shots){
                    if(s.From==s.To){s.From=s.To=first;list.Add(s);}
                    else if(s.From==first)list.Add(s);
                    else Connect(list,first,s.To,s.Reverse);
                    first=s.To;
                }
                p.Shots=list;
            });
        }
        void RefreshView(){Pull();revision++;Seek(cursor.Value/10000d);}
        void Play(){
            if(playing){StopPlay();return;}
            Pull();revision++;playhead=cursor.Value>=10000?0:cursor.Value/10000d;clock.Restart();playing=true;tick.Start();
        }
        void StopPlay(){tick.Stop();clock.Stop();playing=false;}
        void Seek(double u){StopPlay();Position8(u);}
        int shownRevision=-1;
        async void Position8(double u){
            if(world==null||working||loading)return;
            cursor.Value=(int)(FilmRenderer.Clamp(u)*10000);
            time.Text=(film.Seconds*u).ToString("F2")+" / "+film.Seconds+" 秒";
            if(previewing){pending=true;return;}
            previewing=true;
            try{
                do{
                    pending=false;var version=revision;var w=world;var p=film;int frame=Math.Min(p.Frames()-1,(int)(cursor.Value/10000d*p.Frames()));
                    var im=await Task.Run(()=>{
                        if(shownRevision!=version){
                            if(preview!=null)preview.Dispose();
                            double scale=Math.Min(1,820d/Math.Max(p.Width,p.Height));
                            preview=new FilmRenderer(w,p.Copy(),(int)(p.Width*scale),(int)(p.Height*scale));shownRevision=version;
                        }
                        return preview.Still(frame);
                    });
                    var old=display.Image;display.Image=im;if(old!=null)old.Dispose();
                }while(pending);
            }catch(Exception e){StopPlay();status.Text=e.Message;}finally{previewing=false;}
        }
        void Still(){
            if(display.Image==null)return;
            using(var d=new SaveFileDialog{Filter="プレビュー画像|*.png"})if(d.ShowDialog(this)==DialogResult.OK)Disk.Write(d.FileName,s=>display.Image.Save(s,ImageFormat.Png),CancellationToken.None);
        }

        string ProjectFile(){Guid id;if(!Guid.TryParseExact(film.Id,"N",out id))throw new IOException("IDエラー");return Path.Combine(Home,id.ToString("N")+".movie.json");}
        void Save(){
            Pull();world.Check(film);film.Validate();var file=ProjectFile();
            if(File.Exists(file))File.Copy(file,file+"."+Guid.NewGuid().ToString("N")+".bak");
            FilmJob.Atomic(file,film);RefreshFiles();status.Text="保存しました　"+file;
        }
        void RefreshFiles(){
            if(working)return;
            projects.Items.Clear();jobs.Items.Clear();
            foreach(var file in new DirectoryInfo(Home).GetFiles("*.movie.json").OrderByDescending(f=>f.LastWriteTime)){
                try{projects.Items.Add(Disk.Read<Movie>(file.FullName));}catch(Exception ex){status.Text=ex.Message;}
            }
            foreach(var file in new DirectoryInfo(Home).GetFiles("*.job.json").OrderBy(f=>f.CreationTime)){
                try{
                    var j=Disk.Read<Ticket>(file.FullName);
                    if(j.Status=="処理中")j.Status="中断";jobs.Items.Add(j);
                }catch(Exception ex){status.Text=ex.Message;}
            }
            if(projects.Items.Count>0)projects.SelectedIndex=0;if(jobs.Items.Count>0)jobs.SelectedIndex=jobs.Items.Count-1;
        }
        BankWorld Resolve(Movie p){
            if(p.Source!="")return null;
            if(db==null)throw new IOException("対応するバンクを開いてください。");
            var w=BankWorld.List(db).FirstOrDefault(x=>x.Id==p.World);if(w==null)throw new IOException("世界が見つかりません。元のバンクを開いてください。");return w;
        }
        async void Recover(){
            try{
                Ready();using(var d=new OpenFileDialog{InitialDirectory=Home,Filter="動画プロジェクト履歴|*.bak;project.json;*.movie.json"}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    var p=Disk.Read<Movie>(d.FileName);p.Validate();p.Name+=" 復旧";p.Id=Guid.NewGuid().ToString("N");
                    await OpenWorld(Resolve(p),p.Source,p);
                }
            }catch(Exception ex){status.Text=ex.Message;}
        }
        async void Restore(){
            try{var p=projects.SelectedItem as Movie;if(p==null)return;p.Validate();await OpenWorld(Resolve(p),p.Source,p.Copy());}catch(Exception ex){status.Text=ex.Message;}
        }
        void Estimate(){
            Pull();var p=film;p.Validate();
            long bytes=p.EstimateBytes(),space=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(pathBox.Text))).AvailableFreeSpace;
            double units=p.Frames()*p.Width*(double)p.Height/2073600;
            estimate.Text=string.Format("概算　全 {0:N0} フレーム　メモリ {1} MiB　空き {2:F1} GiB\r\n一時 {3:F1} MiB　完成 {4:F1} MiB\r\n描画 {5:F0} 秒　エンコード待ち等 {6:F0} 秒（試験PC換算）",p.Frames(),p.EstimateMemory(),space/1073741824d,(bytes+p.Seconds*192000L)/1048576d,bytes/1048576d,units/55,units/95);
        }
        static string FileOf(Ticket t){return Path.Combine(Home,FilmWorld.Digest(t.Folder)+".job.json");}
        void Enqueue(bool low,bool short8){
            Ready();StopPlay();if(!File.Exists(ff.Text))throw new IOException("出力設定から FFmpeg を指定し、動画環境を確認してください。");Estimate();var p=film.Copy();
            if(low){
                double q=Math.Min(1,720d/Math.Max(p.Width,p.Height));p.Width=Math.Max(128,(int)(p.Width*q/2)*2);p.Height=Math.Max(128,(int)(p.Height*q/2)*2);p.Name+=" 試験";p.Preset="ultrafast";
                if(short8)p.Seconds=Math.Min(5,p.Seconds);
            }
            p.Validate();var required=world.Rights(p);string folder=Path.Combine(Path.GetFullPath(pathBox.Text),"Cinema-"+Guid.NewGuid().ToString("N"));
            if(!p.Public&&(new Uri(folder).IsUnc||new DriveInfo(Path.GetPathRoot(folder)).DriveType==DriveType.Network))throw new IOException("個人用はローカル出力先を選択してください。");
            if(p.Public&&MessageBox.Show(this,"公開用のテキスト・クレジットに個人情報がないことを確認してください。\r\n"+p.Title+"\r\n"+p.End+"\r\n"+required+"\r\n予約しますか？","公開範囲",MessageBoxButtons.YesNo)!=DialogResult.Yes)throw new OperationCanceledException("予約を取り消しました。");
            var j=new Ticket{Film=p,Folder=folder,WorldTitle=world.Title,Encoder=new FilmJob(folder,ff.Text).FF,Status="待機"};
            FilmJob.Atomic(FileOf(j),j);jobs.Items.Add(j);jobs.SelectedItem=j;tabs.SelectedIndex=4;status.Text="予約済み "+folder;
        }
        void Retry(){
            if(working)return;var ticket=jobs.SelectedItem as Ticket;if(ticket==null)return;
            if(File.Exists(Path.Combine(ticket.Folder,"movie.mp4")))throw new IOException("完成済みです。再出力には新しい予約を追加してください。");
            ticket.Status="待機";FilmJob.Atomic(FileOf(ticket),ticket);StartJobs();
        }
        async void StartJobs(){
            if(working||loading)return;StopPlay();working=true;stop=new CancellationTokenSource();
            for(int i=0;i<4;i++)tabs.TabPages[i].Enabled=false;
            try{
                while(previewing)await Task.Delay(50);
                if(preview!=null){preview.Dispose();preview=null;shownRevision=-1;}
                foreach(var job in jobs.Items.Cast<Ticket>().Where(j=>j.Status=="待機").ToArray()){
                    if(stop.IsCancellationRequested)break;
                    jobs.SelectedItem=job;bar.Value=0;job.Status="処理中";FilmJob.Atomic(FileOf(job),job);
                    try{
                        var token=stop.Token;var p=job.Film;
                        var sourceWorld=Resolve(p);
                        active=new FilmJob(job.Folder,job.Encoder);
                        debug.Text=job+"  "+p.Frames()+" フレーム\r\n"+job.Folder;status.Text="世界の版と使用許可を確認しています";
                        await Task.Run(()=>{
                            var w=new FilmWorld(sourceWorld==null?p.Source:sourceWorld.Folder,db,sourceWorld);
                            active.Run(w,p,token,(s,n)=>BeginInvoke(new Action(()=>{bar.Value=n;status.Text=s;})));
                        });
                        job.Status="完了";Stats();if(job.Play9){job.Play9=false;try{Process.Start(active.Final);}catch{status.Text="試写はジョブから開けます。";}}
                    }catch(OperationCanceledException){job.Status="中断";status.Text="中断しました。確定した区間を再利用できます。";}
                    catch(Exception ex){job.Status="失敗";job.Error=ex.Message;debug.Text=ex.Message;status.Text="失敗　"+ex.Message;}
                    finally{
                        active=null;FilmJob.Atomic(FileOf(job),job);jobs.Items[jobs.Items.IndexOf(job)]=job;
                    }
                }
            }catch(Exception ex){debug.Text=ex.Message;}
            finally{working=false;stop.Dispose();stop=null;for(int i=0;i<4;i++)tabs.TabPages[i].Enabled=true;}
        }
        void OpenResult(bool folder){
            var j=jobs.SelectedItem as Ticket;if(j==null)return;
            var file=folder?j.Folder:Path.Combine(j.Folder,"movie.mp4");
            if(folder?!Directory.Exists(file):!File.Exists(file))throw new IOException("まだ作成されていません。");Process.Start(file);
        }
        void Stats(){
            var j=jobs.SelectedItem as Ticket;if(j==null)return;
            if(j.Status=="失敗"){debug.Text=j.Error+"\r\n"+j.Folder;return;}
            var a=Disk.Read<FilmStats>(Path.Combine(j.Folder,"progress.json"));
            debug.Text=string.Format("{0}　{1} / {2} フレーム　再利用 {3}\r\n経過 {4:F2} 秒　描画 {5:F2} fps　平均 {6:F2} ms\r\nエンコード待ち {7:F2} 秒　音声・結合 {8:F2} 秒\r\n最大メモリ {9:F1} MiB　FFmpeg {10:F1} MiB\r\n一時 {11:N0} B　完成 {12:N0} B\r\n読取 {13:F0} ms　デコード等 {14:F0} ms\r\nキャッシュ最大 {15} 件　高精細合成 {16} 回\r\n{17}\r\n{18}",a.State,a.Completed,a.Expected,a.Reused,a.Elapsed,a.RenderFPS,1000/Math.Max(.01,a.RenderFPS),a.EncoderMs/1000,a.AudioMs/1000,a.Peak/1048576d,a.ChildPeak/1048576d,a.Temp,a.Bytes,a.ReadMs,a.DecodeMs,a.Cache,a.High,j.Folder,a.Probe);
        }
        internal async Task Demo8(){
            for(int i=0;i<600&&(world==null||previewing||loading);i++)await Task.Delay(100);
            if(world==null)throw new Exception(status.Text);
            name.Text="光の回廊";Save();Save();Seek(.12);while(previewing)await Task.Delay(50);
            Shot8("studio");tabs.SelectedIndex=1;line.Items[1].Selected=true;angle.Value=18;ApplyShot();History(false);History(true);
            if(film.Shots[1].Angle!=18)throw new Exception("undo/redo");
            Seek(.34);while(previewing)await Task.Delay(50);Shot8("timeline");
            tabs.SelectedIndex=3;Estimate();Shot8("output");
            seconds.Value=2;pathBox.Text=Path.Combine(Home,"queue");
            Enqueue(true,false);Enqueue(true,false);StartJobs();
            for(int i=0;i<1200&&working;i++)await Task.Delay(100);
            if(working||jobs.Items.Cast<Ticket>().Count(t=>File.Exists(Path.Combine(t.Folder,"movie.mp4")))<2)throw new IOException("queue "+debug.Text);
            Shot8("jobs");File.WriteAllText("evidence8/ui.txt","Save / Undo / Redo / queue 2 jobs OK");
        }
        void Shot8(string key){
            Application.DoEvents();using(var im=new Bitmap(Width,Height)){DrawToBitmap(im,new Rectangle(Point.Empty,Size));im.Save("evidence8/"+key+".png",ImageFormat.Png);}
        }
    }
    internal static void TrialUI8(){
        Cinema.Home=Path.GetFullPath("lab/v8/ui-"+Guid.NewGuid().ToString("N"));using(var f=new Cinema(null,null,Path.GetFullPath("photo13"),true)){
            Exception error=null;f.Shown+=async(s,e)=>{try{await f.Demo8();}catch(Exception ex){error=ex;}finally{f.Close();}};
            Application.Run(f);if(error!=null)throw error;
        }
    }
}
