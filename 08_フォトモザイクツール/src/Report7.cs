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


class Report7Data {
    public class Row {
        public string Id,Name;public int In,Out,Scc,Self,Visits;
        public bool Fresh,Reached;public double RMSE,SSIM;
    }
    public List<Row> Items=new List<Row>();
    public string Summary,Start;
    public bool Imported;
    [System.Web.Script.Serialization.ScriptIgnore]public Topology Graph;
    public Report7Data(PhotoBank b,BankWorld w,CancellationToken ct,Action<string,int> progress){
        var s=Shelf.Open(w.Folder);Start=s.Start;s.BankPool=w.Available(b);
        var p=new Placement(s,true);var g=Graph=p.Before;
        var links=p.Original.Values.SelectMany(a=>a.Cells).Where(c=>c.NextWorkId!=null).ToLookup(c=>c.NextWorkId);
        foreach(var work in s.Works){
            ct.ThrowIfCancellationRequested();var key=work.Id;var o=work.Config.Options;
            var row=new Row{Name=work.Name,Id=key,In=links[key].Count(),Out=g.Out[key].Count,Scc=g.Component[key],Reached=g.Seen.Contains(key),Self=p.Original[key].Cells.Count(c=>c.NextWorkId==key),Fresh=Items.Count>=w.Count-w.Added7};
            using(var img=new Bitmap(s.FileOf(work,".jpg")))
            using(var a=Images.Load(s.BankPool[work.TargetId],o.Columns*4,o.Rows*4,o,true,ct))
            using(var small=Images.Scale(img,a.Width,a.Height,o,true)){
                double sum=0;
                for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)sum+=Engine.Difference(a.GetPixel(x,y).ToArgb()&0xffffff,small.GetPixel(x,y).ToArgb()&0xffffff);
                row.RMSE=Math.Sqrt(sum/(3*a.Width*a.Height));row.SSIM=FlowerTrial.Similarity(a,small);
            }
            Items.Add(row);if(Items.Count%5==0)progress("作品を評価 "+Items.Count+" / "+w.Count,Items.Count*100/w.Count);
        }
        var freq=g.Frequency.Values.OrderByDescending(n=>n).ToArray();
        Func<double,double> top=f=>freq.Take((int)Math.Ceiling(w.Pool.Count*f)).Sum()/(double)g.Total;
        var cache=new[]{"thumbs","index6"}.Select(k=>Path.Combine(b.Root,k)).Where(Directory.Exists).Sum(k=>Directory.GetFiles(k).Sum(f=>new FileInfo(f).Length));
        Summary=string.Format("全 {0:N0} タイル　素材 {1} 種 ({2:P1})　最大 {3} 回　上位 1 / 5 / 10% の占有率 {4:P1} / {5:P1} / {6:P1}\r\n到達 {7}/{8}　強連結成分 {9}　自己参照 {10:P2}　新規 {11}　リンク切れ {12}　JPEG 平均 RMSE {13:F2}　SSIM {14:F3}\r\nWeb {15:N0} B　バンクキャッシュ {16:N0} B",
          g.Total,freq.Length,freq.Length/(double)w.Pool.Count,g.PeakUse,top(.01),top(.05),top(.10),g.Seen.Count,w.Count,g.Components,g.Self/(double)Math.Max(1,g.Valid),w.Added7,g.Set-g.Valid,Items.Average(r=>r.RMSE),Items.Average(r=>r.SSIM),w.WebBytes,cache);
    }
    public string Visits{get{return Imported?"未発見 "+Items.Count(r=>r.Visits==0)+" 件（開始点を含む）":"訪問数は未計測。Web の探索記録を読み込めます。";}}
    public void Import(string file){
        var log=Disk.Read<WorldReview.Journey>(file);
        if(log.start!=Start||log.visits==null)throw new Exception("開始作品が一致しません。");
        foreach(var r in Items){int n;log.visits.TryGetValue(r.Id,out n);r.Visits=Math.Max(r.Id==Start?1:0,n);}Imported=true;
    }
    public string Csv(){
        var lines=new List<string>{"id,component,reached,new,inbound,outgoing,self,visits,rmse,ssim"};
        lines.AddRange(Items.Select(r=>BankTrial.Csv(r.Id,r.Scc,r.Reached,r.Fresh,r.In,r.Out,r.Self,Imported?r.Visits.ToString():"",r.RMSE,r.SSIM)));
        return string.Join("\r\n",lines)+"\r\n\r\n"+Summary.Replace(",","")+"\r\n"+Visits;
    }
}
partial class MainWindow {
    sealed partial class BankWindow {
        async void Report7(){
            if(!Ready7())return;var w=CurrentWorld;Report7Data data=null;
            await Job5((ct,p)=>data=new Report7Data(bank,w,ct,p));
            if(data!=null)Guard6(()=>ShowReport7(data,false));
        }
        void ShowReport7(Report7Data data,bool shot){
            using(var f=new LabForm{Text="WORLD QUALITY REPORT   /   NETWORK",Size=new Size(1150,735),Font=Font,BackColor=paper,StartPosition=FormStartPosition.CenterParent}){
                var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false};
                foreach(var title in new[]{"作品","到達","成分","入リンク","接続先","自己参照","訪問","RMSE","SSIM","作品 ID"})list.Columns.Add(title,title=="作品 ID"?305:title=="作品"?150:80);
                var header=TextArea();header.Dock=DockStyle.Top;header.Height=86;
                var path=TextArea();path.Dock=DockStyle.Bottom;path.Height=112;
                var key=new TextBox{Width=146};var group=Pick("すべて","到達不能","新規","未発見","入リンク順","訪問順");
                var scc=Num(0,data.Graph.Components,0);var label=LabelOf("");int page=0;
                var names=data.Items.ToDictionary(a=>a.Id,a=>a.Name);
                Func<IEnumerable<string>,string> join=ids=>string.Join(" → ",ids.Select(i=>names[i]));
                list.SelectedIndexChanged+=(s,e)=>{
                    if(list.SelectedItems.Count==0)return;
                    string k=(string)list.SelectedItems[0].Tag;var g=data.Graph;
                    path.Text=string.Format("部分グラフ（前後各 12 作品まで）\r\n{0}    →    【{1}】    →    {2}\r\n開始からの最短経路　{3}",string.Join("・",g.In[k].Take(12).Select(i=>names[i])),names[k],string.Join("・",g.Out[k].Take(12).Select(i=>names[i])),g.Seen.Contains(k)?join(g.PathTo(k)):"到達不能");
                };
                Action show=()=>{
                    var rows=data.Items.Where(r=>(r.Name+" "+r.Id).IndexOf(key.Text,StringComparison.OrdinalIgnoreCase)>=0&&(scc.Value==0||scc.Value==r.Scc));
                    switch(group.SelectedIndex){
                        case 1:rows=rows.Where(r=>!r.Reached);break;
                        case 2:rows=rows.Where(r=>r.Fresh);break;
                        case 3:rows=rows.Where(r=>data.Imported&&r.Visits==0);break;
                        case 4:rows=rows.OrderByDescending(r=>r.In);break;
                        case 5:rows=rows.OrderByDescending(r=>r.Visits);break;
                    }
                    int total=rows.Count(),pages=Math.Max(1,(total+39)/40);page=Math.Min(pages-1,Math.Max(0,page));
                    label.Text=(page+1)+" / "+pages;header.Text=data.Summary+"　"+data.Visits;
                    list.BeginUpdate();list.Items.Clear();path.Clear();
                    foreach(var r in rows.Skip(page*40).Take(40)){
                        var item=new ListViewItem(new[]{(r.Fresh?"＋ ":"")+r.Name,r.Reached?"○":"×",r.Scc.ToString(),r.In.ToString(),r.Out.ToString(),r.Self.ToString(),data.Imported?r.Visits.ToString():"—",r.RMSE.ToString("F2"),r.SSIM.ToString("F3"),r.Id}){Tag=r.Id,UseItemStyleForSubItems=false};
                        if(r.Fresh)item.ForeColor=accent;
                        item.SubItems[3].BackColor=Color.FromArgb(255,255-125*r.In/Math.Max(1,data.Items.Max(x=>x.In)),195);
                        if(data.Imported)item.SubItems[6].BackColor=Color.FromArgb(255-(int)(130d*r.Visits/Math.Max(1,data.Items.Max(x=>x.Visits))),232,248);
                        list.Items.Add(item);
                    }
                    list.EndUpdate();if(list.Items.Count>0)list.Items[0].Selected=true;
                };
                EventHandler reset=(s,e)=>{page=0;show();};key.TextChanged+=reset;group.SelectedIndexChanged+=reset;scc.ValueChanged+=reset;
                Action import=()=>Guard6(()=>{using(var d=new OpenFileDialog{Filter="探索記録|*.json"})if(d.ShowDialog(f)==DialogResult.OK){data.Import(d.FileName);show();}});
                Action save=()=>Guard6(()=>{using(var d=new SaveFileDialog{Filter="JSON|*.json|CSV|*.csv"})if(d.ShowDialog(f)==DialogResult.OK)
                  using(var stream=new FileStream(d.FileName,FileMode.CreateNew))using(var sw=new StreamWriter(stream,Encoding.UTF8))sw.Write(d.FilterIndex==1?Disk.Json().Serialize(data):data.Csv());});
                var bar=Flow(LabelOf("検索"),key,group,LabelOf("成分 0=全"),scc,Btn("前",()=>{page--;show();}),label,Btn("次",()=>{page++;show();}),Btn("訪問記録",import),Btn("全件保存",save,true));
                f.Controls.AddRange(new Control[]{list,path,bar,header});show();
                if(shot)f.Shown+=(s,e)=>f.BeginInvoke(new Action(()=>{using(var im=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(im,new Rectangle(Point.Empty,f.Size));im.Save("evidence/v0.7/report.png",ImageFormat.Png);}f.Close();}));
                f.ShowDialog(this);
            }
        }
    }
}
