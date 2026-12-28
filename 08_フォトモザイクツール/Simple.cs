using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;

partial class MainWindow {
    void SimpleMode(){using(var w=new Simple(this))w.ShowDialog(this);}
    sealed class Simple : Form {
        readonly string[] steps={"素材フォルダ","最初の画像","作品数と画質","自動生成","自動関連付け","結果の確認","Web 出力","鑑賞開始"};
        readonly Label[] nav=new Label[8];
        readonly Label title=LabelOf(""),message=LabelOf(""),status=LabelOf("");
        readonly Panel content=new Panel();
        readonly Button next,back;
        readonly ComboBox count=Picker("10 作品　お試し","30 作品　標準","100 作品　本格"),
                          quality=Picker("軽量　20 × 15","標準　32 × 24","高精細　40 × 30");
        readonly CheckBox allow=new CheckBox{Text="配置した素材すべての高精細な切り抜きも含める",AutoSize=true};
        readonly ProgressBar progress=new ProgressBar();
        readonly PictureBox preview=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=ink};
        readonly MainWindow host;
        readonly string trial;
        CancellationTokenSource running;
        int step,total,skipped;
        string folder,target,directory,output,report;
        Settings opt;
        Shelf shelf;
        public Exception Failure;
        protected override void Dispose(bool disposing){
            if(disposing){preview.Dispose();allow.Dispose();quality.Dispose();count.Dispose();}
            base.Dispose(disposing);
        }
        static ComboBox Picker(params string[] labels){
            var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=215};c.Items.AddRange(labels);c.SelectedIndex=0;return c;
        }
        static void Place(Control parent,Control child,int x,int y){child.Location=new Point(x,y);parent.Controls.Add(child);}
        public Simple(MainWindow main,string test=null){
            host=main;trial=test;
            Text="PHOTO MOSAIC LAB   /   かんたん作成";ClientSize=new Size(860,540);
            Font=main.Font;BackColor=paper;ForeColor=ink;StartPosition=FormStartPosition.CenterParent;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedDialog;
            var rail=new Panel{Dock=DockStyle.Left,Width=200,BackColor=ink};Controls.Add(rail);
            var logo=LabelOf("MOSAIC   /   04");logo.Font=new Font("Segoe UI",13,FontStyle.Bold);logo.ForeColor=Color.Turquoise;Place(rail,logo,22,28);
            for(int i=0;i<8;i++){
                var l=nav[i]=LabelOf("   0"+(i+1)+"     "+steps[i]);l.AutoSize=false;l.TextAlign=ContentAlignment.MiddleLeft;l.Size=new Size(180,43);Place(rail,l,10,78+i*52);
            }
            title.Font=new Font(Font.FontFamily,18,FontStyle.Bold);Place(this,title,232,28);
            message.MaximumSize=new Size(565,105);Place(this,message,235,89);
            content.Size=new Size(595,236);Place(this,content,235,195);
            progress.Size=new Size(570,7);Place(this,progress,235,439);
            status.MaximumSize=new Size(560,33);status.ForeColor=accent;Place(this,status,235,452);
            back=Btn("戻る",()=>{if(running!=null)running.Cancel();else ShowStep(step==5?2:step-1);});Place(this,back,232,490);
            next=Btn("次へ",Advance,true);Place(this,next,645,490);
            quality.SelectedIndex=1;count.SelectedIndexChanged+=Estimate;quality.SelectedIndexChanged+=Estimate;
            FormClosing+=(s,e)=>{if(running!=null){running.Cancel();e.Cancel=true;}};
            FormClosed+=(s,e)=>{if(preview.Image!=null)preview.Image.Dispose();};
            ShowStep(0);
        }
        void Estimate(object sender,EventArgs e){
            total=new[]{10,30,100}[count.SelectedIndex];int c=new[]{20,32,40}[quality.SelectedIndex];
            opt=new Settings{Columns=c,Rows=c*3/4,Pixels=48,Tint=35,Mode=4,Distance=1,Strict=true};
            double factor=c*c/1600d;
            message.Text=string.Format("目安　生成 約 {0:F1} 秒　メモリ 約 {1} MiB　保存 約 {2:F0} MiB\r\n実測 1,000 素材・40 × 30・約 0.5 秒/作を面積換算。\r\n初回分析・関連付け・高精細素材の追加容量を除く参考値です。",.5*total*factor,opt.Memory/1048576+64,2.5*total*factor);
        }
        void PreviewFile(string file){
            using(var stream=File.OpenRead(file))
            using(var source=Images.Decode(stream,new Photo())){
                if(preview.Image!=null)preview.Image.Dispose();
                preview.Image=Images.Scale(source,360,216,new Settings{Fit=true},false);
            }
            preview.Size=new Size(360,216);Place(content,preview,0,0);
        }
        void CaptureStep(){
            if(trial==null)return;
            Refresh();
            using(var b=new Bitmap(Width,Height)){
                DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));
                b.Save(Path.Combine(trial,"step"+(step+1)+".png"));
            }
        }
        void ShowStep(int n){
            step=n;content.Controls.Clear();status.Text="";message.Text="";progress.Value=n*100/7;
            for(int i=0;i<8;i++){
                nav[i].BackColor=i==step?accent:ink;nav[i].ForeColor=i==step?Color.White:Color.LightSteelBlue;
            }
            title.Text=steps[n];back.Visible=n>0&&n<7;back.Text="戻る";next.Enabled=true;
            next.Text=new[]{"次へ","次へ","生成を開始","生成中","関連付け中","出力範囲を確認","確認して出力","ブラウザで鑑賞"}[n];
            if(n==0||n==1){
                message.Text=n==0?"写真やイラストが入ったフォルダを選びます。サブフォルダも検索します。\r\n元画像には変更を加えません。":"最初に表示する画像を選びます。この画像も素材に含めます。\r\n残りの目標は重複を除いた素材から自動的に選びます。";
                if(n==1&&target!=null)PreviewFile(target);
                if(n==0)Place(content,Btn("以前の作品を編集",()=>{
                    using(var d=new FolderBrowserDialog{Description="かんたん作成の作業フォルダ（catalog.json）",SelectedPath=Path.Combine(Path.GetDirectoryName(ShelfRoot),"simple")}){
                        if(d.ShowDialog(this)!=DialogResult.OK)return;
                        try{
                            if(!File.Exists(Path.Combine(d.SelectedPath,"catalog.json")))throw new IOException("catalog.json がありません");
                            using(var m=new Manager(host,Shelf.Open(d.SelectedPath))){
                                m.ShowDialog(this);
                                if(m.Edit!=null){host.Job("作品復元",async(ct,p)=>await host.ReadBatch(m.Edit,true,ct,p));Close();}
                            }
                        }catch(Exception ex){MessageBox.Show(ex.Message);}
                    }
                }),0,58);
                var pick=Btn(n==0?"フォルダを選択":"画像を選択",()=>{
                    if(n==0){
                        using(var d=new FolderBrowserDialog())if(d.ShowDialog(this)==DialogResult.OK)folder=d.SelectedPath;
                    }else using(var d=new OpenFileDialog())if(d.ShowDialog(this)==DialogResult.OK){
                        try{PreviewFile(d.FileName);target=d.FileName;}catch(Exception ex){MessageBox.Show(ex.Message);target=null;}
                    }
                    ShowStep(n);
                });
                Place(content,pick,n==0?0:388,0);status.Text=n==0?folder:target;next.Enabled=!string.IsNullOrEmpty(status.Text);
            }else if(n==2){
                Estimate(null,null);Place(content,count,0,0);Place(content,quality,235,0);
                var l=LabelOf("部分色 4 × 4　／　48 px　／　補正 35%　／　中央切り抜き\r\n同じ画像の隣接を禁止。CIRCULATION で全作品の相互到達を目指します。\r\n素材が不足した場合は条件を保ったまま停止します。\r\n生成後、出力先と高精細素材の範囲を選べます。");
                Place(content,l,0,74);
            }else if(n<=4){
                message.Text=n==3?"写真を分析し、作品を順に作成しています。":"使用制限と画質を確認しながら、作品間の経路をつないでいます。";
                back.Text="キャンセル";next.Enabled=false;progress.Value=0;
                if(n==4)PreviewFile(shelf.FileOf(shelf.Works[0],".jpg"));
            }else if(n==5){
                message.Text=report;
                PreviewFile(shelf.FileOf(shelf.Works[0],".jpg"));
                Place(content,Btn("詳細結果",()=>MessageBox.Show(this,report,"CIRCULATION")),380,0);
                Place(content,Btn("作業場所を開く",()=>Process.Start(directory)),380,55);
                status.Text="読み込めなかったファイル "+skipped+" 件　／　ローカル作業用 catalog.json を保存しました";
            }else if(n==6){
                message.Text=total+" 作品すべてのモザイク画像・縮小画像・配置情報を出力します。\r\nモザイク内には素材写真と最初の画像が見える形で含まれます。\r\n画像の利用権と、写っている人のプライバシーをご確認ください。";
                Place(content,allow,0,8);
                Place(content,LabelOf("チェックを外すと完成画像のみの方式 A で鑑賞します。\r\n高精細素材を含めると方式 D・E で細部まで拡大できます。\r\nファイルの出力だけでは LAN 接続も外部公開も開始しません。"),0,56);
            }else{
                message.Text="Web 出力が完了しました。ブラウザで AUTO JOURNEY を選ぶと\r\n最初の作品から自動探索できます。";
                Place(content,Btn("出力先を開く",()=>Process.Start(output)),0,0);
                Place(content,Btn("動画を作る",()=>OpenCinema(this,null,null,output),true),240,0);
                Place(content,Btn("LAN 閲覧の設定",()=>OpenViewer(this,output,true)),0,55);
                Place(content,Btn("詳細設定で編集",()=>{using(var m=new Manager(host,shelf)){m.ShowDialog(this);if(m.Edit!=null){host.Job("作品復元",async(ct,p)=>await host.ReadBatch(m.Edit,true,ct,p));Close();}}}),0,110);
                status.Text=output;
            }
            CaptureStep();
        }
        void GenerateAll(CancellationToken ct,Action<string,int> update){
            var bad=new List<string>();bool hit;
            var photos=new List<Photo>{Images.Analyze(target,opt,ct,out hit)};
            var unique=new HashSet<string>{photos[0].Id};
            var files=Expand(new[]{folder},bad,ct);
            for(int i=0;i<files.Count;i++){
                ct.ThrowIfCancellationRequested();
                try{var p=Images.Analyze(files[i],opt,ct,out hit);if(unique.Add(p.Id))photos.Add(p);}
                catch(OperationCanceledException){throw;}catch(Exception){bad.Add(files[i]);}
                if(i%10==0)update("素材分析  "+(i+1)+" / "+files.Count,100*i/files.Count);
            }
            skipped=bad.Count;
            if(photos.Count<total)throw new Exception("重複を除き "+photos.Count+" 枚です。"+total+" 枚以上の異なる画像を用意してください。");
            directory=Path.Combine(trial??Path.Combine(Path.GetDirectoryName(ShelfRoot),"simple"),Guid.NewGuid().ToString("N"));
            shelf=Shelf.Open(directory);
            var names=photos.Select(p=>p.Path).ToArray();
            for(int i=0;i<total;i++){
                var p=photos[i==0?0:1+(i-1)*(photos.Count-1)/(total-1)];
                shelf.Add(new Project{Target=p.Path,Files=names,Options=opt},"作品 "+(i+1),p.Id).Publish=true;
            }
            shelf.Batch(shelf.Works,false,ct,update);
            var failed=shelf.Works.FirstOrDefault(w=>w.Revision==null);
            if(failed!=null)throw new Exception(failed.Failure);
        }
        async void Advance(){
            if(step==7){OpenViewer(this,output,false);return;}
            if(step==0||step==1||step==5){ShowStep(step+1);return;}
            bool exporting=step==6,hd=allow.Checked;
            if(exporting){
                string parent=trial;
                if(trial==null){
                    using(var d=new FolderBrowserDialog{Description="出力用の新規フォルダを置く場所"}){if(d.ShowDialog(this)!=DialogResult.OK)return;parent=d.SelectedPath;}
                    if(MessageBox.Show(this,total+" 作品のモザイク・縮小画像・配置情報"+(hd?"と配置済み素材すべての高精細画像":"のみ")+"を出力しますか？","Web 出力範囲",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                }
                output=Path.Combine(parent,"Mosaic-"+Guid.NewGuid().ToString("N").Substring(0,10));
                next.Enabled=allow.Enabled=false;back.Text="キャンセル";
            }
            running=new CancellationTokenSource();var ct=running.Token;
            Action<string,int> update=(s,v)=>BeginInvoke(new Action(()=>{if(running!=null&&ct==running.Token){status.Text=s;progress.Value=Math.Min(100,v);}}));
            try{
                if(exporting){
                    await Task.Run(()=>{
                        var pub=new Publication();
                        if(hd)pub.Allowed.UnionWith(Publication.Candidates(shelf,ct).Keys);
                        shelf.Export(output,Path.Combine(Application.StartupPath,"viewer"),false,ct,update,pub);
                    });
                    ShowStep(7);
                }else{
                    ShowStep(3);
                    await Task.Run(()=>GenerateAll(ct,update));
                    ShowStep(4);
                    await Task.Run(()=>{
                        var plan=new Placement(shelf,true);
                        plan.Plan("CIRCULATION",ct,update);plan.Apply(ct);
                        report=plan.After.Summary()+"\r\n"+string.Format("RGB RMSE  {0:F2} → {1:F2}　配置変更 {2} 件",plan.Rmse,plan.NewRmse,plan.Changes.Count)+"\r\n"+plan.Reason;
                        if(plan.After.Seen.Count<total&&plan.Reason=="")report+="開始作品からの経路が不足しています。素材を追加してください。";
                    });
                    ShowStep(5);
                }
            }catch(Exception e){
                if(trial!=null)Failure=e;
                ShowStep(exporting?6:2);
                if(trial==null)MessageBox.Show(this,e is OperationCanceledException?"中止しました":e.Message);
            }finally{running.Dispose();running=null;allow.Enabled=true;}
        }
        public async Task Trial(string source,string first){
            folder=source;target=first;ShowStep(0);
            next.PerformClick();next.PerformClick();next.PerformClick();
            while(running!=null)await Task.Delay(100);
            if(Failure!=null)throw Failure;
            if(step!=5)throw new Exception("生成ステップ "+step);
            next.PerformClick();allow.Checked=true;CaptureStep();next.PerformClick();
            while(running!=null)await Task.Delay(100);
            if(Failure!=null)throw Failure;
            if(step!=7)throw new Exception("出力ステップ "+step);
            File.WriteAllText(Path.Combine(trial,"result.txt"),report+"\r\n"+Publication.Verify(output)+"\r\n"+shelf.Seconds+" s "+shelf.ExportBytes+" bytes");
            await Task.Run(()=>TestServer(output,trial));
        }
    }
}
