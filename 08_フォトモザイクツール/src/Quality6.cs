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


class WorldReview {
    public class Item {
        public int No,Used,Max,Inbound,Visits,Self;
        public string Name;public bool Reached;
        public double Error,SSIM,Tint,Region,Texture,Repeat;
    }
    public List<Item> Items=new List<Item>();
    public class Journey {public string start {get;set;} public Dictionary<string,int> visits {get;set;} public int paths {get;set;}}
    public Journey Actual;
    public string Summary;
    [System.Web.Script.Serialization.ScriptIgnore] public List<Studio> Drafts=new List<Studio>();
    public string Proposals="";
    readonly PhotoBank bank;readonly BankWorld world;readonly Placement plan;
    public WorldReview(PhotoBank b,BankWorld w,CancellationToken ct){
        bank=b;world=w;var shelf=Shelf.Open(w.Folder);shelf.BankPool=w.Available(b);
        plan=new Placement(shelf,true);var g=plan.Before;
        var visits=shelf.Works.ToDictionary(a=>a.Id,a=>0);
        var transitions=new HashSet<string>();string cur=shelf.Start;
        var rng=new Random(42);
        for(int step=0;step<100;step++){
            visits[cur]++;var next=g.Out[cur].OrderBy(x=>x).ToArray();if(next.Length==0)break;
            var dest=next[rng.Next(next.Length)];transitions.Add(cur+dest);cur=dest;
        }
        for(int i=0;i<shelf.Works.Count;i++){
            ct.ThrowIfCancellationRequested();
            var doc=new Studio(b,w,i,plan);var work=doc.W;var cells=doc.M.Cells;
            using(var canvas=doc.Render()){
                var a=doc.Metrics(canvas);
                var raw=Disk.Json().Deserialize<LayoutData>(Disk.Json().Serialize(doc.M));
                foreach(var c in raw.Cells)c.TintPercent=0;
                using(var baseline=plan.Render(work,raw,ct)){
                    Items.Add(new Item{No=i+1,Name=work.Name,Reached=g.Seen.Contains(work.Id),Error=a[0],SSIM=a[1],Used=(int)a[2],Max=(int)a[3],Tint=a[4],Region=a[5],Repeat=1-a[2]/cells.Count,
                      Texture=FlowerTrial.Texture(canvas)/Math.Max(.00001,FlowerTrial.Texture(baseline)),Inbound=g.In[work.Id].Count,Visits=visits[work.Id],Self=cells.Count(c=>c.NextWorkId==work.Id)});
                }
            }
        }
        Items=Items.OrderByDescending(a=>a.Error).ToList();
        Summary=string.Format("{0}  ／  {1} 作品    素材 {2} / {3}  ({4:P1})    平均 RMSE {5:F2}    SSIM {6:F3}    Web {7:F2} MiB\r\n到達 {8}/{1}   強連結成分 {9}   自己参照 {10}   乱歩シミュレーション  発見 {11}/{1}   経路 {12} 種   実際の鑑賞記録とは別集計",
            w.Name,w.Count,g.Frequency.Count,shelf.BankPool.Count,g.Frequency.Count/(double)shelf.BankPool.Count,Items.Average(a=>a.Error),Items.Average(a=>a.SSIM),w.WebBytes/1048576d,g.Seen.Count,g.Components,g.Self,visits.Count(p=>p.Value>0),transitions.Count);
    }
    public void Propose(int count,CancellationToken ct){
        Drafts.Clear();Proposals="";
        foreach(var row in Items.Take(count)){
            ct.ThrowIfCancellationRequested();
            var d=new Studio(bank,world,row.No-1,plan);var r=new Studio.Run{Limit=d.O.MaxTint,Seed=d.O.Seed};
            int[] ids=Enumerable.Range(0,d.M.Cells.Count).Where(i=>!d.Fixed(i)&&d.M.Cells[i].NextWorkId==null).ToArray();
            if(ids.Length==0)continue;
            using(ct.Register(()=>r.Stop=true))d.Improve(ids,r,x=>{});
            ct.ThrowIfCancellationRequested();
            if(r.Delta.Count==0||r.Delta.Any(p=>p.Value.NextWorkId!=null))continue;
            d.Apply(r.Delta);
            using(var b=d.Render()){
                double e=d.Metrics(b)[0];
                if(e>=row.Error)continue;
                Drafts.Add(d);Proposals+=string.Format("{0}    RMSE {1:F3} → {2:F3}    {3} マス   {4} ms\r\n",row.Name,row.Error,e,r.Delta.Count,r.Time);
            }
        }
    }
    public void Commit(){
        foreach(var d in Drafts){d.Save();plan.Original[d.W.Id]=d.M;}
        Drafts.Clear();
    }
}
partial class MainWindow {
    internal class Quality6:LabForm {
        readonly PhotoBank bank;readonly BankWorld world;
        readonly ListView grid=new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,MultiSelect=false,HideSelection=false};
        readonly TextBox label=new TextBox{Dock=DockStyle.Top,Height=75,Multiline=true,ReadOnly=true,BackColor=ink,ForeColor=Color.White,BorderStyle=BorderStyle.None};
        readonly TextBox notes=new TextBox{Dock=DockStyle.Bottom,Height=118,Multiline=true,ReadOnly=true,BackColor=paper,ScrollBars=ScrollBars.Vertical};
        readonly NumericUpDown n=Num(1,100,3);
        WorldReview report; CancellationTokenSource run;
        public Quality6(PhotoBank b,BankWorld w){
            bank=b;world=w;ClientSize=new Size(1210,685);Font=new Font("Yu Gothic UI",10);
            Text="WORLD QUALITY REPORT    /    "+w.Name;StartPosition=FormStartPosition.CenterParent;
            var bar=Strip(paper,52);
            bar.Controls.AddRange(new Control[]{Btn("作品を編集",Open6,true),Btn("再評価",()=>Analyze(false)),LabelOf("誤差の大きい順に"),n,Btn("WORLD OPTIMIZER",()=>Analyze(true),true),Btn("中断",()=>{if(run!=null)run.Cancel();}),Btn("改善案を確定",Commit6),Btn("JSON 保存",Export6),Btn("訪問記録を開く",Journey6)});
            foreach(string col in new[]{"作品","RMSE","SSIM","模様保持","補正","使用種","最大回数","再利用","到達","入次数","自己参照","模擬訪問","重要部誤差"})grid.Columns.Add(col,90);
            grid.DoubleClick+=(s,e)=>Open6();Controls.Add(grid);Controls.Add(notes);Controls.Add(bar);Controls.Add(label);
            Shown+=(s,e)=>Analyze(false);FormClosing+=(s,e)=>{if(run!=null){e.Cancel=true;run.Cancel();}};
        }
        public bool Done{get{return run==null;}}
        async void Analyze(bool improve){
            if(run!=null||improve&&report==null)return;
            run=new CancellationTokenSource();int count=(int)n.Value;
            notes.Text="処理中…";
            try{
                if(improve){
                    await Task.Run(()=>report.Propose(count,run.Token));
                    notes.Text=report.Proposals==""?"制約を維持して誤差を下げられる案はありませんでした。":report.Proposals+"未確定です。確認後に「改善案を確定」を押してください。";
                }else{
                    report=null;grid.Items.Clear();
                    report=await Task.Run(()=>new WorldReview(bank,world,run.Token));
                    label.Text="\r\n   "+report.Summary.Replace("\r\n","\r\n   ");
                    foreach(var a in report.Items){
                        var item=new ListViewItem(new[]{a.Name,a.Error.ToString("F2"),a.SSIM.ToString("F3"),a.Texture.ToString("P1"),a.Tint.ToString("F1")+"%",a.Used.ToString(),a.Max.ToString(),a.Repeat.ToString("P1"),a.Reached?"可":"不可",a.Inbound.ToString(),a.Self.ToString(),a.Visits.ToString(),a.Region==0?"—":a.Region.ToString("F2")}){Tag=a.No-1};
                        if(!a.Reached)item.ForeColor=Color.Firebrick;
                        else if(grid.Items.Count%2==0)item.BackColor=paper;grid.Items.Add(item);
                    }
                    notes.Text="誤差が大きい順です。ダブルクリックで編集できます。\r\n模様保持は無補正との輝度差比です。模擬訪問は最大100回の乱歩で、実際の AUTO JOURNEY とは異なります。";
                }
            }catch(Exception ex){if(report!=null)report.Drafts.Clear();notes.Text=ex.Message;}
            finally{run.Dispose();run=null;}
        }
        void Open6(){
            if(run!=null||grid.SelectedItems.Count==0)return;
            Guard6(()=>{using(var f=new Editor6(new Studio(bank,world,(int)grid.SelectedItems[0].Tag))){f.ShowDialog(this);if(f.Saved)Analyze(false);}});
        }
        void Commit6(){
            if(run!=null||report==null||report.Drafts.Count==0)return;
            if(MessageBox.Show(report.Proposals+"この案を保存しますか？","世界の更新",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            Guard6(()=>{report.Commit();Analyze(false);});
        }
        void Journey6(){
            if(run!=null||report==null)return;
            using(var f=new OpenFileDialog{Filter="AUTO JOURNEY|*.json"})if(f.ShowDialog()==DialogResult.OK)Guard6(()=>{
                var a=Disk.Read<WorldReview.Journey>(f.FileName);
                var shelf=Shelf.Open(world.Folder);
                if(a.start!=shelf.Start||a.visits==null||a.visits.Keys.Any(k=>!shelf.Works.Any(w=>w.Id==k)))throw new Exception("この世界の訪問記録を選択してください。");
                report.Actual=a;
                notes.Text="AUTO JOURNEY 実測　開始作品込み発見 "+a.visits.Keys.Union(new[]{a.start}).Count()+"/"+world.Count+"　経路 "+a.paths+" 種\r\n"+
                  string.Join("　",shelf.Works.Select(w=>w.Name+"  "+(a.visits.ContainsKey(w.Id)?a.visits[w.Id]:0)+" 回"));
            });
        }
        void Export6(){
            if(run!=null||report==null)return;
            using(var f=new SaveFileDialog{Filter="JSON|*.json"})if(f.ShowDialog()==DialogResult.OK)Guard6(()=>Disk.Save(f.FileName,report,CancellationToken.None));
        }
    }
}
