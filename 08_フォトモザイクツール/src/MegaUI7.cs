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


partial class MainWindow {
    public static void ShowMegaTrial(PhotoBank b,bool scenes=false){
        using(var f=new BankWindow(b)){
            f.Shown+=(s,e)=>f.BeginInvoke(new Action(()=>{if(scenes)f.Scenes7();else f.Capture7();}));
            Application.Run(f);
        }
    }
    sealed partial class BankWindow {
        readonly TabPage megaTab=new TabPage("  MEGA   /   拡張・高解像度・復元  ");
        readonly NumericUpDown mem7=Num(512,8192,2048),wide7=Num(64,32000,8192),high7=Num(64,32000,6144),add7=Num(1,10000,3),number7=Num(1,10000,1);
        readonly Choice workers7=Pick("1","2","4","自動"),block7=Pick("128","256","512"),mode7=Pick("軽量","完全","移行");
        readonly CheckBox always7=new CheckBox{AutoSize=true,Text="300作品未満も並列化"},bridge7=new CheckBox{Checked=true,AutoSize=true,Text="既存の未固定枠から接続を提案"},sources7=new CheckBox{Enabled=false,AutoSize=true,Text="元画像もコピーする"};
        readonly ListBox backups7=new ListBox{Width=532,Height=98,HorizontalScrollbar=true},history7=new ListBox{Width=570,Height=100,HorizontalScrollbar=true};
        readonly Label selected7=Heading(""),estimate7=LabelOf("");
        readonly TextBox result7=TextArea();
        void MegaUI(){
            tabs.TabPages.Add(megaTab);workers7.SelectedIndex=mode7.SelectedIndex=1;block7.SelectedIndex=2;
            var frame=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,Padding=new Padding(12)};
            Func<int,FlowLayoutPanel> panel=width=>new FlowLayoutPanel{Width=width,Height=680,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=Color.White,Padding=new Padding(12)};
            var a=panel(610);var b=panel(570);frame.Controls.AddRange(new Control[]{a,b});megaTab.Controls.Add(frame);
            Action<FlowLayoutPanel,Control[]> row=(side,c)=>{var bar=Flow(c);bar.Dock=DockStyle.None;bar.Width=side.Width-36;bar.Height=47;side.Controls.Add(bar);};
            a.Controls.Add(selected7);
            row(a,new Control[]{Btn("世界を選ぶ",()=>tabs.SelectedTab=world),Btn("素材登録へ",()=>tabs.SelectedTab=library),Btn("ネットワーク・品質",Report7,true)});
            a.Controls.Add(Heading("01    GROWING WORLD"));
            row(a,new Control[]{LabelOf("追加数"),add7,bridge7,Btn("候補を作る",()=>Grow7((int)add7.Value),true)});
            a.Controls.Add(LabelOf("素材登録後、差分分析を済ませてください。確定前に変更内容を表示します。"));
            a.Controls.Add(history7);
            row(a,new Control[]{Btn("履歴を更新",List7),Btn("現状を記録",()=>Guard6(()=>{if(Ready7()){Version7.Capture(CurrentWorld,"手動記録");List7();}})),Btn("選んだ状態に戻す",Rollback7)});
            a.Controls.Add(Heading("02    画像ピラミッド   /   分割 JPEG"));
            row(a,new Control[]{LabelOf("作品番号"),number7,LabelOf("幅"),wide7,LabelOf("高さ"),high7});
            row(a,new Control[]{LabelOf("ブロック px"),block7,Btn("分割出力・再開",Write7,true)});
            estimate7.MaximumSize=new Size(560,70);a.Controls.Add(estimate7);
            wide7.ValueChanged+=Estimate7;high7.ValueChanged+=Estimate7;block7.SelectedIndexChanged+=Estimate7;Estimate7(null,null);
            a.Controls.Add(Heading("03    生成の詳細   /   新規世界用"));
            row(a,new Control[]{LabelOf("並列度"),workers7,LabelOf("予算 MiB"),mem7,always7});
            b.Controls.Add(Heading("04    バックアップと復元"));
            b.Controls.Add(LabelOf("非公開用です。ローカルパスや個人情報を含みます。\r\n軽量版の復元には元画像が必要です。"));
            row(b,new Control[]{mode7,sources7,Btn("バックアップ",Backup7,true)});
            mode7.SelectedIndexChanged+=(s,e)=>{sources7.Checked=false;sources7.Enabled=mode7.SelectedIndex==2;};
            b.Controls.Add(backups7);
            row(b,new Control[]{Btn("場所を指定",Browse7),Btn("整合性確認",()=>Restore7(false)),Btn("別の場所に復元",()=>Restore7(true)),Btn("復元先を開く",Open7)});
            b.Controls.Add(Heading("05    DEBUG LAB   /   操作記録"));
            row(b,new Control[]{Btn("10万件検索試験",Bench7),Btn("容量・整理",Capacity7),Btn("計測履歴",()=>result7.Text=Record),Btn("表示を保存",Save7)});
            result7.Size=new Size(530,254);b.Controls.Add(result7);
            result7.Text="AUTO WORLD で対象を選択します。\r\n\r\n分割出力は同じ親フォルダ・作品版・解像度を指定すると再開します。出力先の index.html を開いて拡大できます。\r\n\r\n復元時は現在のバンクを完全バックアップしてから、新しいフォルダを作成します。元画像を移動済みの場合は素材登録から新しい場所を追加してください。";
            megaTab.Enter+=(s,e)=>List7();
        }
        void Estimate7(object s,EventArgs e){
            long bytes=Pyramid7.Estimate((int)wide7.Value,(int)high7.Value);
            estimate7.Text=string.Format("一括描画相当 {0:F1} MiB　ブロック {1:F2} MiB ＋ 素材デコード等\r\n全階層の保存目安 {2:F1} MiB（仮に 0.5 B/画素。内容で変動）",bytes/1048576d,Math.Pow(int.Parse(block7.Value),2)*4/1048576,bytes/6291456d);
        }
        void List7(){
            var w=CurrentWorld;history7.Items.Clear();backups7.Items.Clear();
            selected7.Text=w==null?"AUTO WORLD で世界を作成":string.Format("{0}   /   v{1}    到達 {2} / {3}",w.Name,w.Generation,w.Reached,w.Count);
            if(w!=null&&Directory.Exists(Version7.Folder(w)))foreach(var f in Directory.GetFiles(Version7.Folder(w),"*.json").OrderByDescending(x=>x)){
                try{history7.Items.Add(Disk.Read<Version7>(f));}catch{history7.Items.Add("読取エラー "+f);}
            }
            if(Directory.Exists(Vault7.Home(bank)))foreach(var p in Directory.GetDirectories(Vault7.Home(bank)).Where(x=>!x.EndsWith(".partial")).OrderByDescending(x=>x))backups7.Items.Add(p);
            if(backups7.Items.Count>0)backups7.SelectedIndex=0;
        }
        bool Ready7(){
            var w=CurrentWorld;if(w!=null&&w.Ready==w.Count&&w.Summary!=null)return true;
            MessageBox.Show(this,"AUTO WORLD で完成した世界を選択してください。");return false;
        }
        bool Yes7(string title,string message){return MessageBox.Show(this,message,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
        string Pick7(string title){using(var d=new StudioFolder{Description=title})return d.ShowDialog(this)==DialogResult.OK?d.SelectedPath:null;}
        async void Grow7(int n){
            if(!Ready7())return;var w=CurrentWorld;bool bridge=bridge7.Checked;
            Growth7 draft=null;await Job5((ct,p)=>draft=new Growth7(bank,w,n,bridge,ct,p));
            if(draft==null)return;result7.Text=draft.Summary;
            if(!Yes7("拡張候補",draft.Summary+"\r\nこの変更を適用しますか？"))return;
            await Job5((ct,p)=>draft.Apply(bank));List7();
        }
        async void Rollback7(){
            var v=history7.SelectedItem as Version7;if(!Ready7()||v==null)return;
            var w=CurrentWorld;if(v.World.Id!=w.Id||!Yes7("世界の復元",v+"\r\n現状を記録して選択版に戻しますか？"))return;
            await Job5((ct,p)=>{Version7.Capture(w,"復元前");Version7.Install(bank,w,v.World,v.Catalog);Version7.Capture(v.World,"復元後");});List7();
        }
        async void Write7(){
            if(!Ready7())return;var w=CurrentWorld;
            int index=(int)number7.Value-1,x=(int)wide7.Value,y=(int)high7.Value,size=int.Parse(block7.Value);
            if(index>=w.Count){MessageBox.Show("作品番号を確認してください。");return;}
            string path=Pick7("非公開の作業場所を選択（同一条件で再開）");if(path==null)return;
            string file=null;
            await Job5((ct,p)=>{
                for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)if(File.Exists(Path.Combine(d.FullName,"manifest.json")))throw new IOException("Web 公開フォルダは指定できません。");
                var shelf=Shelf.Open(w.Folder);shelf.BankPool=w.Available(bank);var work=shelf.Works[index];
                Pyramid7.Write(shelf,work,x,y,size,path,ct,p);
                string folder=Path.Combine(path,work.Id+"-"+work.Revision+"-"+x+"x"+y+"-"+size);
                var levels=Disk.Read<Pyramid7>(Path.Combine(folder,"pyramid.json")).levels;
                long bytes=Directory.GetFiles(folder).Sum(f=>new FileInfo(f).Length);
                bank.Db.Put("pyramids7",folder,new long[]{levels.Last().blocks.Sum(t=>new FileInfo(Path.Combine(folder,t.file)).Length),bytes});
                file=Path.Combine(folder,"index.html");
            });
            if(file!=null)result7.Text="出力・検証完了\r\n"+file;
        }
        async void Backup7(){
            int mode=mode7.SelectedIndex;bool originals=mode==2&&sources7.Checked;
            if(originals&&!Yes7("移行用","個人情報を含む可能性のある元画像をコピーしますか？"))return;
            string folder=null;await Job5((ct,p)=>folder=Vault7.Save(bank,mode,originals,ct));List7();
            if(folder!=null)result7.Text="保存完了\r\n"+folder;
        }
        void Browse7(){var folder=Pick7("vault.json のあるバンクバックアップを指定");if(folder!=null){backups7.Items.Add(folder);backups7.SelectedItem=folder;}}
        async void Restore7(bool restore){
            var path=backups7.SelectedItem as string;if(path==null){MessageBox.Show("バックアップを選択してください。");return;}
            Vault7 v=null;await Job5((ct,p)=>v=Vault7.Verify(path,ct));if(v==null)return;
            result7.Text=string.Format("照合完了　{0}　{1}\r\n{2} 件　{3:N0} B\r\n",v.Mode,v.Time,v.Hashes.Count,v.Bytes)+string.Join("\r\n",v.Hashes.Keys.Take(100));
            if(!restore)return;var dest=Pick7("現状を保管し、新しい復元フォルダを作成します");if(dest==null)return;
            string final=null;await Job5((ct,p)=>final=Vault7.Restore(bank,path,dest,ct));List7();
            if(final!=null){result7.Text="復元完了\r\n"+final;if(Yes7("復元完了","復元したバンクを開きますか？"))OpenBank7(final);}
        }
        void Open7(){var path=Pick7("復元した Restored- フォルダを選択");if(path!=null)OpenBank7(path);}
        void OpenBank7(string path){Guard6(()=>{
            if(!File.Exists(Path.Combine(path,"restored.ok"))||!File.Exists(Path.Combine(path,"bank.sqlite"))||string.Equals(path,bank.Root,StringComparison.OrdinalIgnoreCase))throw new IOException("別の復元済みバンクを指定してください。");
            using(var db=new PhotoBank(path))using(var win=new BankWindow(db))win.ShowDialog(this);
        });}
        async void Bench7(){
            var lines=new List<string>{"人工特徴量 / 768回検索（0 構築・1 再利用・2 1件除外）","count,round,indexMs,reuse,indexBytes,queryMs,peakMiB"};
            await Job5((ct,p)=>Trial7.Features(Path.Combine(bank.Root,"debug7"),ct,line=>{lines.Add(line);p("人工特徴量の検索試験",(lines.Count-2)*100/9);}));
            result7.Text=string.Join("\r\n",lines);
        }
        async void Capacity7(){
            string report=null;
            await Job5((ct,p)=>{
                var data=new Dictionary<string,long[]>();bank.Db.Load("pyramids7",data);
                var sizes=data.Where(pair=>Directory.Exists(pair.Key)).Select(pair=>pair.Value).ToArray();
                long backup=0,temp=0;
                if(Directory.Exists(Vault7.Home(bank)))foreach(var f in Directory.EnumerateFiles(Vault7.Home(bank),"*",SearchOption.AllDirectories)){
                    ct.ThrowIfCancellationRequested();if(f.Contains(".partial\\"))temp+=new FileInfo(f).Length;else backup+=new FileInfo(f).Length;
                }
                report=string.Format("保存時集計　高解像度 {0:N0} B　ピラミッド全体 {1:N0} B\r\nバックアップ {2:N0} B　一時保管 {3:N0} B\r\n",sizes.Sum(s=>s[0]),sizes.Sum(s=>s[1]),backup,temp)+BankAdmin.Storage(bank,2048);
            });
            if(report!=null)result7.Text=report;
        }
        void Save7(){Guard6(()=>{using(var d=new SaveFileDialog{Filter="記録|*.txt"})if(d.ShowDialog(this)==DialogResult.OK)using(var f=new FileStream(d.FileName,FileMode.CreateNew))using(var sw=new StreamWriter(f,Encoding.UTF8))sw.Write(result7.Text);});}

        void Scene7(string name){
            using(var im=new Bitmap(Width,Height)){
                DrawToBitmap(im,new Rectangle(Point.Empty,Size));
                im.Save(name+".png",ImageFormat.Png);
            }
        }
        public async void Scenes7(){
            try{
                tabs.SelectedTab=world;count.Text="300";policy.SelectedIndex=6;
                var job=new BankWorld{Name="MEGA 300",Count=300,MegaMode=true,Options=new Settings{Columns=8,Rows=6,Pixels=24,Candidates=64,Strict=true,Tint=35,Policy="STUDIO PRO",Diversity=80}};
                job.Init(bank,new string[0]);ReloadWorlds();int n=0;
                using(var clock=new System.Windows.Forms.Timer{Interval=1200}){
                    clock.Tick+=(s,e)=>{if(n<60)Scene7("lab/v7/build"+(n++).ToString("D3"));};
                    clock.Start();await Job5((ct,p)=>job.Generate(bank,ct,p));clock.Stop();
                }
                if(job.Ready!=job.Count)throw new Exception("生成失敗");
                Scene7("evidence/v0.7/generated");Scene7("lab/v7/build"+(n++).ToString("D3"));
                File.WriteAllText("lab/v7/frames.txt",n.ToString());
                tabs.SelectedTab=megaTab;
                Growth7 draft=null;
                await Job5((ct,p)=>{foreach(var f in Directory.GetFiles("lab/v5/scale/1").OrderBy(x=>x).Skip(310).Take(5))bank.Register(f,false);bank.Scan(ct,p);draft=new Growth7(bank,job,3,true,ct,p);});
                result7.Text=draft.Summary;List7();Scene7("evidence/v0.7/growth-before");
                await Job5((ct,p)=>draft.Apply(bank));List7();Scene7("evidence/v0.7/growth-after");
                if(CurrentWorld.Count!=303)throw new Exception("拡張エラー");
                var vault=await Task.Run(()=>Vault7.Save(bank,1,false,CancellationToken.None));List7();
                var v=Vault7.Verify(vault,CancellationToken.None);
                result7.Text=v.Mode+"　照合完了　"+v.Hashes.Count+" 件　"+v.Bytes+" B\r\n"+string.Join("\r\n",v.Hashes.Keys.Take(12));Scene7("evidence/v0.7/backup");
                string dest=null;await Job5((ct,p)=>dest=Vault7.Restore(bank,vault,bank.Root,ct));List7();
                using(var db=new PhotoBank(dest)){
                    var w=BankWorld.List(db).Single();
                    var plan=new Placement(Shelf.Open(w.Folder),true);
                    if(w.Count!=303||plan.Before.Valid!=plan.Before.Set)throw new Exception("復元エラー");
                    result7.Text="復元完了\r\n"+dest+"\r\n"+w+"\r\n"+plan.Before.Summary();
                    Scene7("evidence/v0.7/restore");
                    File.AppendAllText("evidence/v0.7/tests.txt","300 + 3 restore OK\r\n");
                }
            }catch(Exception ex){File.WriteAllText("evidence/v0.7/scenes-error.txt",ex.ToString());Environment.ExitCode=1;}
            finally{Close();}
        }

        public void Capture7(){
            worlds.SelectedIndex=BankWorld.List(bank).FindIndex(x=>x.Count==1000);tabs.SelectedTab=megaTab;List7();Application.DoEvents();
            using(var im=new Bitmap(Width,Height)){DrawToBitmap(im,new Rectangle(Point.Empty,Size));im.Save("evidence/v0.7/windows.png",ImageFormat.Png);}
            var data=new Report7Data(bank,BankWorld.List(bank).First(x=>x.Count==300),CancellationToken.None,(s,n)=>{});
            File.WriteAllText("evidence/v0.7/report.json",Disk.Json().Serialize(data));ShowReport7(data,true);Close();
        }
    }
}
