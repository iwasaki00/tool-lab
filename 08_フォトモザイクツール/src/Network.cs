using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;

partial class MainWindow {
    class Atlas:Control {
        public Topology Graph;
        public List<Change> Proposals=new List<Change>();
        public Work FocusWork;
        public string Filter="";
        public int Subset;
        public Action UpdateText=delegate{};
        Dictionary<string,PointF> locations=new Dictionary<string,PointF>();
        Dictionary<string,Bitmap> thumbs=new Dictionary<string,Bitmap>();
        float zoom=1;
        Point last; PointF offset;
        float nodeWidth;
        public Atlas(Shelf owner){
            Dock=DockStyle.Fill;DoubleBuffered=true;BackColor=Color.FromArgb(15,26,41);
            foreach(var w in owner.Works.Where(a=>a.Revision!=null)){
                string file=owner.FileOf(w,".thumb.jpg");
                if(File.Exists(file))using(var im=new Bitmap(file))thumbs[w.Id]=new Bitmap(im,94,64);
            }
            Disposed+=(s,e)=>{foreach(var b in thumbs.Values)b.Dispose();};
        }
        public void Refit(){zoom=1;offset=PointF.Empty;Invalidate();}
        protected override void OnResize(EventArgs e){base.OnResize(e);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){
            Capture=true;Focus();last=e.Location;
            foreach(var p in locations)if(Math.Abs(p.Value.X-e.X)<nodeWidth*.54f&&Math.Abs(p.Value.Y-e.Y)<nodeWidth*.51f){
                FocusWork=Graph.Nodes.First(w=>w.Id==p.Key);UpdateText();Invalidate();break;
            }
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(!Capture||e.Button!=MouseButtons.Left)return;
            offset.X+=e.X-last.X;offset.Y+=e.Y-last.Y;last=e.Location;Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e){
            float old=zoom;zoom=Math.Max(.25f,Math.Min(12,zoom*(e.Delta>0?1.18f:1/1.18f)));
            offset.X+=(e.X-Width/2-offset.X)*(1-zoom/old);offset.Y+=(e.Y-Height/2-offset.Y)*(1-zoom/old);Invalidate();
        }
        bool VisibleNode(Work w){
            if(Filter!=""&&w.Name.IndexOf(Filter,StringComparison.OrdinalIgnoreCase)<0&&w.Id.IndexOf(Filter,StringComparison.OrdinalIgnoreCase)<0)return false;
            if(Subset==1)return !Graph.Seen.Contains(w.Id);
            if(Subset==2)return FocusWork==null||w==FocusWork||Graph.In[FocusWork.Id].Contains(w.Id)||Graph.Out[FocusWork.Id].Contains(w.Id);
            if(Subset==3)return FocusWork==null||Graph.Component[w.Id]==Graph.Component[FocusWork.Id];
            if(Subset==4)return Graph.Out[w.Id].Count==0||Graph.In[w.Id].Count==0;
            return true;
        }
        void Edge(Graphics g,string src,string dst,Color color,float thick){
            if(!locations.ContainsKey(src)||!locations.ContainsKey(dst))return;
            var a=locations[src];var b=locations[dst];
            using(var pen=new Pen(color,thick)){
                using(var cap=new AdjustableArrowCap(4,5,true)){
                    pen.CustomEndCap=cap;
                    if(src==dst){g.DrawArc(pen,a.X+nodeWidth*.25f,a.Y-nodeWidth*.64f,nodeWidth*.46f,nodeWidth*.48f,175,282);return;}
                    float dx=b.X-a.X,dy=b.Y-a.Y;
                    float k=.54f*nodeWidth/Math.Max(Math.Abs(dx),Math.Abs(dy)*1.1f);
                    if(k>=.49f)return;
                    g.DrawLine(pen,a.X+dx*k,a.Y+dy*k,b.X-dx*k,b.Y-dy*k);
                }
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);if(Graph==null)return;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;locations.Clear();
            var visible=Graph.Nodes.Where(VisibleNode).OrderBy(w=>Graph.Component[w.Id]).ToList();
            int n=visible.Count;
            if(n==0){g.DrawString("対象作品なし",Font,Brushes.White,30,25);return;}
            int columns=(int)Math.Ceiling(Math.Sqrt(n*(double)Math.Max(1,Width)/Math.Max(1,Height)*.85));
            int rows=(int)Math.Ceiling(n/(double)columns);
            float step=Math.Min(Width/(float)columns,Height/(float)rows)*zoom;
            nodeWidth=Math.Min(125,step*.68f);
            for(int i=0;i<n;i++){
                int row=i/columns,col=i%columns;
                int inRow=Math.Min(columns,n-row*columns);
                locations.Add(visible[i].Id,new PointF(Width/2+offset.X+(col-(inRow-1)*.5f)*step,Height/2+offset.Y+(row-(rows-1)*.5f)*step));
            }
            foreach(var w in visible)foreach(var dest in Graph.Out[w.Id])
                if(n<=32||FocusWork==null||w==FocusWork||dest==FocusWork.Id)
                    Edge(g,w.Id,dest,Color.FromArgb(n>32?95:52,137,187,223),1);
            if(FocusWork!=null){
                foreach(var dest in Graph.Out[FocusWork.Id])Edge(g,FocusWork.Id,dest,Color.FromArgb(165,84,221,190),1.8f);
                var path=Graph.PathTo(FocusWork.Id);for(int i=1;i<path.Count;i++)Edge(g,path[i-1],path[i],Color.Gold,2.7f);
            }
            foreach(var p in Proposals)Edge(g,p.Src.Id,p.Dest.Id,Color.DeepPink,2.3f);
            var palette=new[]{Color.Turquoise,Color.CornflowerBlue,Color.Plum,Color.YellowGreen,Color.LightSkyBlue};
            foreach(var w in visible){
                var pt=locations[w.Id];float d=nodeWidth;
                RectangleF r=new RectangleF(pt.X-d/2,pt.Y-d*.44f,d,d*.88f);
                if(!r.IntersectsWith(ClientRectangle))continue;
                var c=palette[(Graph.Component[w.Id]-1)%palette.Length];
                if(!Graph.Seen.Contains(w.Id))c=Color.OrangeRed;
                if(!Graph.In[w.Id].Union(Graph.Out[w.Id]).Any(a=>a!=w.Id))c=Color.Fuchsia;
                if(w.Id==Graph.Root)c=Color.Gold;
                using(var edge=new Pen(c,w==FocusWork?4:2)){
                    g.FillRectangle(Brushes.Black,r);
                    if(thumbs.ContainsKey(w.Id))g.DrawImage(thumbs[w.Id],r.X,r.Y,d,d*.62f);
                    g.DrawRectangle(edge,r.X,r.Y,d,r.Height);
                }
                if(d>50)TextRenderer.DrawText(g,(w.Id==Graph.Root?"★ ":"")+w.Name,Font,Rectangle.Round(new RectangleF(r.X+2,r.Y+d*.62f,d-4,d*.26f)),c,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                if(w==FocusWork)g.DrawRectangle(Pens.White,r.X-4,r.Y-4,r.Width+8,r.Height+8);
            }
        }
    }
    class Network:LabForm {
        Shelf shelf;
        Placement plan;
        Atlas view;
        ComboBox strategy=new ComboBox{Width=153,DropDownStyle=ComboBoxStyle.DropDownList},subset=new ComboBox{Width=145,DropDownStyle=ComboBoxStyle.DropDownList};
        TextBox search=new TextBox{Width=133},stats=new TextBox{Dock=DockStyle.Top,Height=120,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=paper};
        TextBox detail=new TextBox{Dock=DockStyle.Bottom,Multiline=true,Height=92,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None};
        FlowLayoutPanel controls;Button abort,apply;
        Label status=LabelOf("黄 = 開始・最短経路　赤 = 未到達　紫 = 孤立　ピンク矢印 = 交換案　白枠 = 選択");
        CheckBox only=new CheckBox{Text="Web 対象のみ",AutoSize=true,Checked=true,ForeColor=Color.White,Margin=new Padding(5,7,2,0)};
        CancellationTokenSource busy;
        public Network(Shelf owner,bool test=false){
            shelf=owner;Text="PHOTO MOSAIC LAB    /    作品ネットワーク    0.3.0";Font=new Font("Yu Gothic UI",10);
            ClientSize=new Size(1280,860);MinimumSize=new Size(1080,650);StartPosition=FormStartPosition.CenterParent;BackColor=paper;
            view=new Atlas(shelf);view.UpdateText=Info;
            strategy.Items.AddRange(new[]{"QUALITY","BALANCE","CONNECT","CIRCULATION"});strategy.SelectedIndex=2;
            subset.Items.AddRange(new[]{"全体","到達不能","選択と隣接","同じ強連結成分","入・出次数 0"});subset.SelectedIndex=0;
            search.TextChanged+=(s,e)=>{view.Filter=search.Text.Trim();view.Refit();};
            subset.SelectedIndexChanged+=(s,e)=>{view.Subset=subset.SelectedIndex;view.Refit();};
            controls=Strip(ink,48);
            var label=LabelOf("検索");label.ForeColor=Color.White;
            controls.Controls.AddRange(new Control[]{only,strategy,Btn("改善案を計算",()=>Compute(false),true),Btn("改善前",()=>Display(false)),Btn("改善後",()=>Display(true)),apply=Btn("適用",()=>Compute(true),true),label,search,subset,Btn("全体表示",view.Refit)});
            var foot=Strip(ink,46);foot.Dock=DockStyle.Bottom;status.ForeColor=Color.White;
            foot.Controls.AddRange(new Control[]{abort=Btn("中断",()=>busy.Cancel()),status});abort.Enabled=apply.Enabled=false;
            Controls.AddRange(new Control[]{view,stats,controls,detail,foot});
            only.Checked=shelf.Works.Any(w=>w.Publish&&w.Id==shelf.Start);
            only.CheckedChanged+=(s,e)=>{apply.Enabled=false;Compute(false);};
            strategy.SelectedIndexChanged+=(s,e)=>apply.Enabled=false;
            FormClosing+=(s,e)=>{if(busy!=null){busy.Cancel();e.Cancel=true;}};
            if(!test)Shown+=(s,e)=>Compute(false,true);
        }
        void Info(){
            var a=view.Graph;var w=view.FocusWork;
            if(a==null||w==null)return;
            var path=a.PathTo(w.Id);
            detail.Text=string.Format("{0}　入次数 {1}　出次数 {2}　成分 #{3}　自己参照 {4}\r\n最短経路　{5}\r\n移行先　{6}\r\n交換案　{7}",w.Name,a.In[w.Id].Count,a.Out[w.Id].Count,a.Component[w.Id],a.Out[w.Id].Contains(w.Id)?"あり":"なし",
                path.Count==0?"未到達":string.Join(" → ",path.Select(k=>a.Nodes.First(v=>v.Id==k).Name)),
                string.Join(" / ",a.Nodes.Where(v=>a.Out[w.Id].Contains(v.Id)).Select(v=>v.Name)),
                string.Join(" / ",plan.Changes.Select(c=>c.Src.Name+" #"+c.At+" → "+c.Dest.Name)));
        }
        void Display(bool after){
            if(plan==null)return;
            view.Graph=after?plan.After:plan.Before;
            if(!view.Graph.Nodes.Contains(view.FocusWork))view.FocusWork=view.Graph.Nodes.First(a=>a.Id==shelf.Start);
            view.Proposals=after?plan.Changes:new List<Change>();
            stats.Text=after&&plan.Mode!=null?plan.Report():"現在の配置\r\n"+plan.Before.Summary()+"\r\n改善案を計算すると適用前に結果を比較できます。";
            Info();view.Invalidate();
        }
        async void Compute(bool commit,bool initial=false){
            if(busy!=null)return;
            if(commit&&MessageBox.Show("候補のタイルを置換し、作品画像と配置を更新しますか？","配置を適用",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            var cts=busy=new CancellationTokenSource();var selectedOnly=only.Checked;var mode=strategy.Text;
            controls.Enabled=false;abort.Enabled=true;apply.Enabled=false;
            string previous=status.Text;status.Text="解析中…";
            try{
                var result=await Task.Run(()=>{
                    if(commit)plan.Apply(cts.Token);
                    var p=new Placement(shelf,selectedOnly);
                    if(!commit&&!initial)p.Plan(mode,cts.Token,(t,v)=>BeginInvoke(new Action(()=>{if(busy==cts)status.Text=t+"  "+v+"%";})));
                    return p;
                });
                plan=result;Display(!initial&&!commit);apply.Enabled=plan.Changes.Count>0;
            }catch(OperationCanceledException){}catch(Exception e){MessageBox.Show(e.Message);}
            finally{busy=null;cts.Dispose();controls.Enabled=true;abort.Enabled=false;status.Text=previous;}
        }
        public void PreviewPlan(Placement p){
            plan=p;strategy.SelectedIndex=3;view.FocusWork=p.Changes.Count>0?p.Changes[0].Dest:p.Scope.Last();Display(true);apply.Enabled=p.Changes.Count>0;
        }
    }
}
