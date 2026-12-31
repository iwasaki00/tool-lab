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


class BankAdmin {
    public static void Group(PhotoBank bank,IEnumerable<string> ids,int action){
        string key=Guid.NewGuid().ToString("N");
        foreach(string id in ids.Distinct()){
            var f=bank.Flags(id);f.GroupOverride=action==2?null:action==1?key:Guid.NewGuid().ToString("N");bank.SaveInfo(id);
        }
        bank.Groups();
    }
    public static string History(PhotoBank b,IEnumerable<string> ids){
        var selected=new HashSet<string>(ids);var log=new Dictionary<string,ExportLog>();b.Db.Load("exports6",log);
        var lines=new List<string>();
        foreach(var w in BankWorld.List(b)){
            if(!Directory.Exists(w.Folder))continue;
            var shelf=Shelf.Open(w.Folder);
            foreach(var work in shelf.Works.Where(a=>a.Revision!=null)){
                if(selected.Contains(work.TargetId)||selected.Any(id=>b.Flags(id).Works.ContainsKey(work.Id)))
                    lines.Add("使用中　"+w.Name+"　"+work.Name);
            }
            if(w.Output!=null&&!log.ContainsKey(w.Output))lines.Add("旧出力・要確認　"+w.Output);
        }
        foreach(var e in log){
            foreach(var item in e.Value.Files.Where(p=>p.Value.Any(selected.Contains))){
                string prefix=Path.Combine(e.Key,item.Key);
                lines.Add(e.Value.World+"　"+prefix+".jpg / .small.jpg / .json");
                if(!File.Exists(prefix+".json"))continue;
                var doc=Disk.Read<Publication.WebMap>(prefix+".json");
                foreach(string key in doc.layout.Cells.Where(c=>selected.Contains(c.MaterialId)).SelectMany(c=>new[]{c.DetailId,c.MaterialId}).Where(k=>k!=null&&k.Length==64&&k.All(Uri.IsHexDigit)).Distinct())
                    lines.AddRange(Directory.GetFiles(e.Key,key+"-*.jpg").Select(Path.GetFileName));
            }
        }
        return lines.Count==0?"該当する記録なし":string.Join("\r\n",lines);
    }
    public static string Storage(PhotoBank b,int limit){
        var folder=Path.Combine(b.Root,"thumbs");var tree=Path.Combine(b.Root,"index6");
        var active=new HashSet<string>(b.Rows.Values.Where(r=>r.P!=null).Select(r=>r.P.Thumb),StringComparer.OrdinalIgnoreCase);
        var list=Directory.Exists(folder)?new DirectoryInfo(folder).GetFiles("*.png"):new FileInfo[0];
        long thumbs=list.Sum(x=>x.Length),db=new FileInfo(Path.Combine(b.Root,"bank.sqlite")).Length;
        long index=Directory.Exists(tree)?new DirectoryInfo(tree).GetFiles("*.kd").Sum(x=>x.Length):0;
        var candidates=list.Where(f=>!active.Contains(f.FullName)).ToArray();
        var stats=string.Format("DB {0:F2} MiB　縮小画像 {1:F2} MiB　索引 {2:F2} MiB　上限 {3} MiB　{4}",db/1048576d,thumbs/1048576d,index/1048576d,limit,thumbs+index>limit*1048576L?"上限超過":"範囲内");
        var history=new Dictionary<string,string>();b.Db.Load("storage6",history);
        b.Db.Put("storage6",DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),stats);
        return stats+"\r\n"+string.Join("\r\n",BankWorld.List(b).Select(w=>w.Name+"    作業 "+w.LocalBytes+" B    Web "+w.WebBytes+" B"))+
          "\r\n\r\n容量確認履歴\r\n"+string.Join("\r\n",history.OrderByDescending(p=>p.Key).Take(20).Select(p=>p.Key+"  "+p.Value))+
          "\r\n\r\n現在の登録から未参照の縮小画像 "+candidates.Length+" 件。復元用に残し、自動削除しません。\r\n"+string.Join("\r\n",candidates.Select(f=>f.Name+"  "+f.Length+" B"));
    }
}
partial class MainWindow {
    internal static void ShowTrial(PhotoBank b,BankWorld w){
        using(var f=new BankWindow(b)){
            f.Shown+=async(s,e)=>{await Task.Delay(400);f.Trial6(w);await Task.Delay(450);Shot6(f,"auto-world");f.Close();};
            Application.Run(f);
        }
    }
    sealed partial class BankWindow {
        public void Trial6(BankWorld w){focus=w.Id;ReloadWorlds();tabs.SelectedTab=world;}
        readonly Choice correction=Pick("従来方式","HSL","Lab","模様保持","適応補正","階調保持（実験）");
        readonly CheckBox dynamicBox=new CheckBox{Text="適応検索",AutoSize=true},protection=new CheckBox{Checked=true,Text="過補正を抑制",AutoSize=true},reselect=new CheckBox{Checked=true,Text="再選択",AutoSize=true};
        readonly NumericUpDown bright6=Num(0,100,90),sat6=Num(0,100,65),hue6=Num(0,100,50),texture6=Num(0,100,75),edge6=Num(0,100,70),quality6=Num(0,100,80),family6=Num(0,160000,0),cap6=Num(0,160000,0),radius6=Num(0,20,1);
        readonly TrackBar mix6=new TrackBar{Minimum=0,Maximum=100,TickFrequency=10,Value=50,Width=250};
        void Settings6(){
            using(var f=new LabForm{Text="新規世界の詳細設定",ClientSize=new Size(495,655),StartPosition=FormStartPosition.CenterParent,Font=Font}){
                var box=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=paper,Padding=new Padding(8)};
                f.Controls.Add(box);
                var first=Flow(dynamicBox,protection,reselect);first.Dock=DockStyle.None;first.Width=460;box.Controls.Add(first);
                AddField(box,"補正方式",correction);AddField(box,"明度 %",bright6);AddField(box,"彩度 %",sat6);AddField(box,"色相 %",hue6);
                AddField(box,"模様保持 %",texture6);AddField(box,"輪郭保持 %",edge6);AddField(box,"再現品質 %",quality6);
                AddField(box,"同一素材上限（0 無制限）",cap6);AddField(box,"類似組上限（0 無制限）",family6);AddField(box,"近接距離",radius6);
                AddField(box,"STUDIO 多様性",mix6);
                box.Controls.Add(LabelOf("新方式は上限 % を使用。従来方式は自動と固定を選択。\r\n一意性が必要な場合は素材配置で UNIQUE を選択。"));
                box.Controls.Add(Btn("設定を反映",f.Close,true));
                f.FormClosing+=(s,e)=>{foreach(Control c in new Control[]{dynamicBox,protection,reselect,correction,bright6,sat6,hue6,texture6,edge6,quality6,cap6,family6,radius6,mix6})c.Parent=null;};
                f.ShowDialog(this);
            }
        }
        void OpenStudio(bool review){
            var w=CurrentWorld;
            if(w==null||w.Ready!=w.Count||w.Summary==null){MessageBox.Show("生成が完了した世界を選択してください。");return;}
            Guard6(()=>{
                if(review){using(var f=new Quality6(bank,w))f.ShowDialog(this);}
                else{
                    if(part.Value>w.Count)throw new Exception("作品番号を確認してください。");
                    using(var f=new Editor6(new Studio(bank,w,(int)part.Value-1)))f.ShowDialog(this);
                }
                focus=w.Id;RefreshData();
            });
        }
        void Admin6(){
            if(run!=null)return;
            var photos=Selected().Where(r=>r.P!=null).Select(r=>r.P).GroupBy(p=>p.Id).Select(g=>g.First()).ToList();
            using(var f=new LabForm{Text="素材管理　／　選択 "+photos.Count+" 種",Font=Font,ClientSize=new Size(940,685),StartPosition=FormStartPosition.CenterParent}){
                var view=new FlowLayoutPanel{Dock=DockStyle.Top,Height=148,AutoScroll=true};
                var output=TextArea();output.Dock=DockStyle.Fill;
                var flags=photos.Count>0?bank.Flags(photos[0].Id):new BankFlags();
                var source=new TextBox{Width=155,Text=flags.Source};var license=new TextBox{Width=140,Text=flags.License};var author=new TextBox{Width=135,Text=flags.Author};
                var credit=new CheckBox{AutoSize=true,Text="要表記",Checked=flags.Credit};
                var limit=Num(1,500000,4096);var options=new Dictionary<string,int>();bank.Db.Load("options6",options);
                if(options.ContainsKey("limit"))limit.Value=options["limit"];
                var threshold=Num(1,32,bank.Threshold);var ids=photos.Select(p=>p.Id).ToArray();
                Action<int> group=a=>Guard6(()=>{if(ids.Length==0)return;BankAdmin.Group(bank,ids,a);output.Text="選択画像の類似グループを更新しました。";});
                Action capacity=()=>Guard6(()=>{bank.Db.Put("options6","limit",(int)limit.Value);output.Text=BankAdmin.Storage(bank,(int)limit.Value);});
                var groups=Flow(Btn("選択を結合",()=>group(1)),Btn("個別に分割",()=>group(0)),Btn("自動判定へ",()=>group(2)),LabelOf("類似しきい値"),threshold,Btn("再判定",()=>Guard6(()=>{bank.Threshold=(int)threshold.Value;bank.Db.Put("options6","threshold",bank.Threshold);bank.Groups();output.Text="判定を更新しました。";})));
                var metadata=Flow(LabelOf("出典"),source,LabelOf("許諾"),license,LabelOf("撮影者"),author,credit,Btn("一括保存",()=>Guard6(()=>{
                    if(ids.Length==0||MessageBox.Show(ids.Length+" 種の出典・権利情報を一括更新しますか？","確認",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                    foreach(var id in ids){var a=bank.Flags(id);a.Source=source.Text;a.License=license.Text;a.Author=author.Text;a.Credit=credit.Checked;bank.SaveInfo(id);}
                    output.Text="ローカルの出典情報を保存しました。";
                }),true));
                var disk=Flow(Btn("使用作品・出力履歴",()=>Guard6(()=>output.Text=BankAdmin.History(bank,ids)),true),LabelOf("キャッシュ警告上限 MiB"),limit,Btn("上限を保存・容量確認",capacity));
                f.Controls.AddRange(new Control[]{output,disk,metadata,groups,view});
                foreach(var p in photos.Take(60)){
                    using(var im=new Bitmap(p.Thumb))view.Controls.Add(new PictureBox{Width=108,Height=108,Image=new Bitmap(im),SizeMode=PictureBoxSizeMode.Zoom});
                }
                output.Text="素材バンクの「類似グループ」で写真を複数選択してここを開きます。上段は選択順に先頭60種を表示します。\r\n"+string.Join("\r\n",photos.Select(p=>p.Family.Substring(0,6)+"  "+Path.GetFileName(p.Path)+"   "+(bank.Flags(p.Id).Allowed?"許可":"未許可")));
                f.ShowDialog(this);foreach(PictureBox picture in view.Controls)picture.Image.Dispose();
                RefreshData();
            }
        }
        async void Compare6(){
            string file;using(var d=new OpenFileDialog()){if(d.ShowDialog(this)!=DialogResult.OK)return;file=d.FileName;}
            await Job5((ct,update)=>{
                bool hit;var p=Images.Analyze(file,new Settings(),ct,out hit);
                var pool=bank.Available().Select(r=>r.P).ToList();
                string prefix=Path.Combine(bank.Root,"compare-"+Guid.NewGuid().ToString("N"));
                StudioTrial.Compare(pool,p,prefix,ct);comparison=File.ReadAllText(prefix+".csv");
                update("比較完了。結果を保存できます。",100);
            });
        }
    }
}
