using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Diagnostics;
using System.Text;

partial class MainWindow {
    sealed partial class BankWindow {
        readonly TextBox nameBox=new TextBox{Text="新しい世界",Width=236},tagBox=new TextBox{Width=200},info=TextArea(),log=TextArea();
        readonly Choice theme=Pick(BankWorld.Themes),strategy=Pick(BankWorld.Strategies),policy=Pick(PhotoSearch.Policies),connection=Pick("CIRCULATION","QUALITY","BALANCE","CONNECT"),
          resolution=Pick("16 × 12","24 × 18","32 × 24","40 × 30");
        readonly ComboBox count=new ComboBox{Width=122};
        readonly NumericUpDown seedBox=Num(0,int.MaxValue,42),kBox=Num(0,50000,64),tintBox=Num(0,100,50),part=Num(1,10000,1),append=Num(1,300,1);
        readonly CheckBox auto=new CheckBox{Text="自動補正",Checked=true,AutoSize=true},approved=new CheckBox{Text="公開許可済みの素材だけで生成",AutoSize=true};
        readonly ListBox worlds=new ListBox{Width=650,Height=148,HorizontalScrollbar=true};
        readonly Label targets=LabelOf("初期作品も自動選択");
        readonly PictureBox cover=new PictureBox{Size=new Size(210,156),SizeMode=PictureBoxSizeMode.Zoom,BackColor=ink};
        readonly PictureBox chart=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};
        List<string> chosen=new List<string>();
        string focus,report="",comparison="";
        BankWorld CurrentWorld{get{return worlds.SelectedItem as BankWorld;}}
        void ChooseTargets(){
            chosen=Selected().Where(r=>r.P!=null).Select(r=>r.P.Id).Distinct().ToList();
            if(chosen.Count==0){MessageBox.Show("素材を選択してください。");return;}
            targets.Text=chosen.Count+" 枚を先頭から指定　"+chosen[0].Substring(0,8);
            tabs.SelectedTab=world;
        }
        static Label Heading(string label){
            var l=LabelOf(label);l.ForeColor=accent;l.Font=new Font("Yu Gothic UI",12,FontStyle.Bold);return l;
        }
        void WorldUI(){
            var left=new FlowLayoutPanel{Width=456,Height=740,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=paper,Padding=new Padding(4)};
            var right=new FlowLayoutPanel{Width=700,Height=740,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=Color.White,Padding=new Padding(12)};
            var frame=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Padding=new Padding(8)};
            frame.Controls.AddRange(new Control[]{left,right});world.Controls.Add(frame);
            count.Items.AddRange(new[]{"10","30","100","300","1000","3000","10000"});count.DropDownStyle=ComboBoxStyle.DropDown;count.Text="10";strategy.Width=178;theme.Width=155;connection.Width=158;policy.Width=143;policy.SelectedIndex=3;
            left.Controls.Add(Heading("01   新しい世界を設計"));
            AddField(left,"世界名",nameBox);AddField(left,"テーマ",theme);AddField(left,"CUSTOM 用タグ",tagBox);
            left.Controls.Add(LabelOf("自然・動物・街・思い出はタグで選別。COLOR は高彩度。"));
            AddField(left,"作品数（直接入力可）",count);AddField(left,"目標選択",strategy);
            left.Controls.Add(targets);left.Controls.Add(Btn("初期作品を自動選択に戻す",()=>{chosen.Clear();targets.Text="初期作品も自動選択";}));
            AddField(left,"素材配置",policy);AddField(left,"検索候補数　0 は全件",kBox);
            AddField(left,"接続改善",connection);AddField(left,"乱数シード",seedBox);
            AddField(left,"分割数　48 px / 枚",resolution);
            var tintRow=Flow(auto,LabelOf("上限 / 固定値 (%)"),tintBox);tintRow.Dock=DockStyle.None;tintRow.Width=420;left.Controls.Add(tintRow);
            var more=Flow(approved,Btn("詳細設定",Settings6));more.Dock=DockStyle.None;more.Width=435;left.Controls.Add(more);left.Controls.Add(Btn("世界を作成して自動生成",CreateWorld,true));
            right.Controls.Add(Heading("02   世界ライブラリ"));right.Controls.Add(worlds);
            worlds.SelectedIndexChanged+=(s,e)=>WorldDetail();
            var row=Flow(Btn("再開",()=>GenerateWorld(false),true),Btn("複製",Duplicate),Btn("追加",Append),append,Btn("作品番号を再生成",()=>GenerateWorld(true)),part);
            row.Width=660;row.Dock=DockStyle.None;right.Controls.Add(row);
            var editing=Flow(Btn("指定番号の作品を編集",()=>OpenStudio(false),true),Btn("世界の品質レポート・改善",()=>OpenStudio(true)));editing.Dock=DockStyle.None;editing.Width=660;right.Controls.Add(editing);
            info.Size=new Size(425,170);var view=Flow(cover,info);view.Dock=DockStyle.None;view.Size=new Size(660,190);right.Controls.Add(view);
            right.Controls.Add(Heading("03   確認と鑑賞"));
            right.Controls.Add(LabelOf("未許可の素材や目標を含む世界は出力できません。\r\n更新は新しいフォルダに保存し、前回の出力を残します。"));
            var export=Flow(Btn("Web 出力・更新",ExportWorld,true),Btn("鑑賞開始",()=>ViewWorld(false)),Btn("LAN 閲覧",()=>ViewWorld(true)),Btn("作業場所",()=>{if(CurrentWorld!=null&&Directory.Exists(CurrentWorld.Folder))Process.Start(CurrentWorld.Folder);}));
            export.Dock=DockStyle.None;export.Width=660;right.Controls.Add(export);
            FormClosed+=(s,e)=>{if(cover.Image!=null)cover.Image.Dispose();if(chart.Image!=null)chart.Image.Dispose();};
        }
        void ReloadWorlds(){
            string id=focus??(CurrentWorld==null?null:CurrentWorld.Id);focus=null;
            worlds.Items.Clear();var list=BankWorld.List(bank);
            worlds.Items.AddRange(list.ToArray());
            if(list.Count>0)worlds.SelectedIndex=Math.Max(0,list.FindIndex(w=>w.Id==id));
        }
        void WorldDetail(){
            var w=CurrentWorld;if(w==null)return;
            info.Text=w.Name+"   "+w.Created+"\r\n"+w.Theme+" / "+BankWorld.Strategies[w.Strategy]+"  seed "+w.Options.Seed+"\r\n素材 "+w.Pool.Count+" 種　1作品の利用上限 "+Math.Min(1,w.Options.Columns*w.Options.Rows/(double)Math.Max(1,w.Pool.Count)).ToString("P1")+"　世界で使用 "+w.Used+" 種　"+w.Options.Policy+"　候補 "+(w.Options.Dynamic?"適応":w.Options.Candidates.ToString())+"\r\n"+w.Summary+"\r\n生成 "+w.Elapsed+" ms　作業 "+w.LocalBytes+" B　Web "+w.WebBytes+" B\r\n"+w.Output+"\r\nID "+w.Id;
            if(cover.Image!=null){cover.Image.Dispose();cover.Image=null;}
            var r=bank.Rows.Values.FirstOrDefault(a=>a.P!=null&&a.P.Id==w.Start);
            if(r!=null&&File.Exists(r.P.Thumb))using(var src=Image.FromFile(r.P.Thumb))cover.Image=new Bitmap(src);
        }
        async void CreateWorld(){
            int n;
            if(!int.TryParse(count.Text,out n)||n<1||n>bank.Rows.Count){MessageBox.Show("作品数は登録数以内の正の整数で指定してください。");return;}
            int cols=new[]{16,24,32,40}[resolution.SelectedIndex];
            var w=new BankWorld{Threads=new[]{1,2,4,0}[workers7.SelectedIndex],MemoryMiB=(int)mem7.Value,MegaMode=always7.Checked,Name=nameBox.Text,Theme=theme.Value,Tag=tagBox.Text,Count=n,Strategy=strategy.SelectedIndex,LinkMode=connection.Value,
                Options=new Settings{Dynamic=dynamicBox.Checked,Correction=correction.SelectedIndex,Light=(int)bright6.Value,Sat=(int)sat6.Value,Hue=(int)hue6.Value,Texture=(int)texture6.Value,Edges=(int)edge6.Value,Fidelity=(int)quality6.Value,Diversity=mix6.Value,Reselect=reselect.Checked,Protect=protection.Checked,Limit=(int)cap6.Value,FamilyLimit=(int)family6.Value,Distance=(int)radius6.Value,Columns=cols,Rows=cols*3/4,Pixels=48,Policy=policy.Value,Candidates=(int)kBox.Value,AutoTint=auto.Checked,MaxTint=(int)tintBox.Value,Tint=(int)tintBox.Value,Seed=(int)seedBox.Value,Strict=true}};
            bool filter=approved.Checked;focus=w.Id;
            await Job5((ct,p)=>{w.Init(bank,chosen,filter);w.Generate(bank,ct,p);});
        }
        async void GenerateWorld(bool partial){
            var w=CurrentWorld;if(w==null)return;
            int index=partial?(int)part.Value-1:-1;
            if(index>=w.Count){MessageBox.Show("作品番号が範囲を超えています。");return;}
            if(!partial&&w.Ready==w.Count&&w.Summary!=null){line.Text="生成済みです。";return;}
            if(partial&&!Yes7("指定作品を再生成","この作品の編集内容を置き換えますか？"))return;
            await Job5((ct,p)=>{if(w.Ready==w.Count&&w.Summary!=null)Version7.Capture(w,"再生成前");w.Generate(bank,ct,p,index);});
        }
        void Append(){Grow7((int)append.Value);}
        async void Duplicate(){
            var w=CurrentWorld;if(w==null)return;
            await Job5((ct,p)=>focus=Version7.Clone(bank,w,ct,p).Id);
        }
        async void ExportWorld(){
            var w=CurrentWorld;if(w==null)return;
            string parent;
            using(var pick=new FolderBrowserDialog{Description="新規Webフォルダの保存先"}){if(pick.ShowDialog(this)!=DialogResult.OK)return;parent=pick.SelectedPath;}
            int permitted=0;
            await Job5((ct,p)=>permitted=w.Scope(bank).Count);
            if(permitted==0)return;
            if(MessageBox.Show(this,w.Count+" 作品の完成画像、配置情報、縮小画像と許可済み目標・素材 "+permitted+" 種のうち配置された高精細画像を出力しますか？\r\n"+w.Summary,"公開範囲の確認",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            string dest=Path.Combine(parent,"World-"+Guid.NewGuid().ToString("N").Substring(0,12));
            await Job5((ct,p)=>w.Export(bank,dest,ct,p));
        }
        async void ViewWorld(bool lan){
            var w=CurrentWorld;if(w==null||w.Output==null){MessageBox.Show("先に Web 出力を実行してください。");return;}
            bool ok=false;await Job5((ct,p)=>{w.Scope(bank);ok=true;});if(ok)OpenViewer(this,w.Output,lan);
        }
        void LabUI(){
            log.Dock=DockStyle.Bottom;log.Height=195;
            var bar=Flow(Btn("色の不足を調べる",()=>Inspect(false),true),Btn("配置・検索・補正を比較",()=>Inspect(true)),Btn("STUDIO 比較",Compare6),Btn("結果を保存",SaveReport),LabelOf("比較用の目標画像を選択します。"));
            lab.Controls.AddRange(new Control[]{chart,log,bar});
        }
        void Plot(){
            var pool=bank.Rows.Values.Where(r=>r.P!=null&&!r.Missing&&!excludedPaths.Contains(r.Path)&&bank.Flags(r.P.Id).Enabled).GroupBy(r=>r.P.Id).Select(g=>g.First().P).ToList();
            var img=new Bitmap(1080,416);
            using(var g=Graphics.FromImage(img))
            using(var pen=new SolidBrush(ink))
            using(var fill=new SolidBrush(accent)){
                g.Clear(Color.White);int index=0;
                Action<string,string[],Func<Photo,int>> hist=(label,bins,key)=>{
                    int x=12+index%4*267,y=10+index/4*204;index++;
                    g.DrawString(label,Font,pen,x,y);
                    int[] freq=new int[bins.Length];foreach(var p in pool)freq[key(p)]++;
                    int max=Math.Max(1,freq.Max());
                    for(int i=0;i<bins.Length;i++){
                        int top=y+28+i*23;
                        fill.Color=index==1?new[]{Color.IndianRed,Color.Goldenrod,Color.SeaGreen,Color.DarkTurquoise,Color.RoyalBlue,Color.MediumPurple,Color.SlateGray}[i]:accent;
                        g.DrawString(bins[i],Font,pen,x,top);g.FillRectangle(fill,x+70,top+4,110*freq[i]/max,12);
                        g.DrawString(freq[i].ToString("N0"),Font,pen,x+185,top);
                    }
                };
                hist("平均色",new[]{"赤","黄","緑","水色","青","紫","無彩色"},p=>Hue(p.Average));
                hist("明度",new[]{"暗","中","明"},Tone);
                hist("彩度",new[]{"低","中","高"},p=>Math.Min(2,(int)(Color.FromArgb(p.Average).GetSaturation()*3)));
                hist("縦横比",new[]{"横","縦","正方形"},p=>p.Width==p.Height?2:p.Oriented().Width>p.Oriented().Height?0:1);
                hist("解像度",new[]{"<1 MP","1–4 MP","4–12 MP","12 MP+"},p=>p.Width*p.Height<1000000?0:p.Width*p.Height<4000000?1:p.Width*p.Height<12000000?2:3);
                hist("使用回数",new[]{"未使用","1–4","5–19","20+"},p=>p.Past==0?0:p.Past<5?1:p.Past<20?2:3);
                hist("形式",new[]{"JPEG","PNG","WebP","HEIF系","AVIF","TIFF","その他"},p=>p.Format=="JPEG"?0:p.Format=="PNG"?1:p.Format=="WebP"?2:p.Format.StartsWith("HEI")?3:p.Format=="AVIF"?4:p.Format=="TIFF"?5:6);
                hist("輪郭の強さ",new[]{"弱","中","強"},p=>p.Edge<6?0:p.Edge<18?1:2);
            }
            if(chart.Image!=null)chart.Image.Dispose();chart.Image=img;
            var list=bank.Rows.Values.Where(r=>r.P!=null).ToArray();
            report="DB "+new FileInfo(Path.Combine(bank.Root,"bank.sqlite")).Length+" bytes　有効キャッシュ "+list.Select(r=>r.P).GroupBy(p=>p.Id).Sum(g=>g.First().ThumbBytes).ToString("N0")+" bytes　完全一致 "+list.Count(r=>r.Copies>1)+" 件　類似 "+list.Count(r=>r.Similar>1)+" 件\r\n"+
                string.Join("  ",list.GroupBy(r=>r.P.Format).Select(g=>g.Key+" "+g.Count()+" 件 平均 "+g.Average(r=>r.Millis).ToString("F2")+" ms"))+"\r\n"+
                string.Join("\r\n",worlds.Items.Cast<BankWorld>().Select(w=>w+"　"+w.Elapsed+" ms"))+"\r\n"+Record;
            log.Text=comparison+"\r\n"+report;
        }
        async void Inspect(bool compare){
            string file;using(var d=new OpenFileDialog()){if(d.ShowDialog(this)!=DialogResult.OK)return;file=d.FileName;}
            await Job5((ct,update)=>{
                bool hit;var p=Images.Analyze(file,new Settings(),ct,out hit);
                var pool=bank.Available().Select(r=>r.P).ToList();
                if(pool.Count==0)throw new Exception("素材を登録してください。");
                if(compare)comparison=BankTrial.Benchmark(p,pool,ct,update);
                else{
                    var names=new[]{"赤","黄","緑","水色","青","紫","無彩色"};
                    using(var small=Images.Load(p,64,64,new Settings(),true,ct)){
                        var pixels=Images.Sample(small,0,0,64);
                        var deficits=Enumerable.Range(0,7).Select(i=>new{label=names[i],gap=pixels.Count(rgb=>Hue(rgb)==i)/4096d-pool.Count(q=>Hue(q.Average)==i)/(double)pool.Count}).Where(a=>a.gap>.03).OrderByDescending(a=>a.gap);
                        comparison="目標に対して不足する色（構成比差） "+string.Join("、",deficits.Select(a=>a.label+" "+a.gap.ToString("P1")))+"\r\n";
                        double gap=p.Brightness-pool.Average(q=>q.Brightness);
                        comparison+=Math.Abs(gap)>15?(gap>0?"明るい":"暗い")+"素材を追加してください。":"平均明度は近いです。";
                        double edge=0;for(int i=1;i<pixels.Length;i++)if(i%64!=0)edge+=Math.Sqrt(Engine.Difference(pixels[i-1],pixels[i])/3d);
                        comparison+=edge/4032>pool.Average(q=>q.Edge)*1.4?" 輪郭や模様がはっきりした素材を補ってください。":"";
                    }
                }
            });
        }
        void SaveReport(){
            using(var d=new SaveFileDialog{Filter="JSON|*.json|比較表 CSV|*.csv",FileName="bank-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    if(d.FilterIndex==1)Disk.Save(d.FileName,new{report,comparison,worlds=BankWorld.List(bank).Select(w=>new{w.Name,w.Used,w.Count,w.Elapsed,w.Reached,w.Connected,w.LocalBytes,w.WebBytes}).ToArray()},CancellationToken.None);
                    else Disk.Write(d.FileName,s=>{var a=Encoding.UTF8.GetBytes(comparison);s.Write(a,0,a.Length);},CancellationToken.None);
                }catch(Exception e){MessageBox.Show(e.Message);}
            }
        }
    }
}
