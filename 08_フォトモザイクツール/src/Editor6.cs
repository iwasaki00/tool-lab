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
    static ComboBox Menu6(params string[] values){
        var c=new ComboBox{Width=136,DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(values);c.SelectedIndex=0;return c;
    }
    static void Guard6(Action a){try{a();}catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"MOSAIC ART STUDIO");}}
    static void Image6(PictureBox p,Image im){var old=p.Image;p.Image=im;if(old!=null)old.Dispose();}
    static PictureBox Picture6(){return new PictureBox{BackColor=ink,SizeMode=PictureBoxSizeMode.Zoom,Dock=DockStyle.Fill};}
    internal static void Shot6(Form f,string name){using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,f.Width,f.Height));b.Save("evidence/v0.6/"+name+".png",ImageFormat.Png);}}
    internal sealed partial class Editor6:LabForm {
        readonly Studio d;readonly PictureBox art=Picture6(),before=Picture6(),best=Picture6(),curve=Picture6();
        readonly FlowLayoutPanel side=new FlowLayoutPanel{Dock=DockStyle.Right,Width=416,AutoScroll=true,Padding=new Padding(6),BackColor=paper};
        readonly Label stats=LabelOf(""),hint=LabelOf("");
        readonly ListView list=new ListView{Width=380,Height=196,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
        readonly ImageList thumbs=new ImageList{ImageSize=new Size(42,42),ColorDepth=ColorDepth.Depth32Bit};
        readonly HashSet<int> selected=new HashSet<int>{0};
        readonly NumericUpDown fidelity=Num(1,100,70),tint=Num(0,100,35),x=Num(0,100,50),y=Num(0,100,50),zoom=Num(100,300,100),weight=Num(1,10,4),
            steps=Num(1,500000,300),seconds=Num(1,3600,20),stale=Num(1,500000,300),seed=Num(0,int.MaxValue,42),interval=Num(100,5000,500),
            max=Num(0,100,50),div=Num(0,100,30),history=Num(1,1000,80),budget=Num(1,512,16);
        readonly ComboBox method=Menu6("固定","HSL","Lab","模様保持","適応補正","階調保持（実験）"),preset=Menu6("QUICK","STANDARD","DEEP","CUSTOM"),scope=Menu6("全体","選択範囲","重要領域"),algorithm=Menu6("適応局所探索","ランダム探索");
        readonly List<double[]> trend=new List<double[]>();
        Studio.Run running,pending;int start=-1,hot=-1;bool compare;int first;
        public bool Saved;
        public Editor6(Studio doc){
            d=doc;Font=new Font("Yu Gothic UI",9);Text="MOSAIC ART EDITOR   /   "+d.W.Name;
            ClientSize=new Size(1260,820);StartPosition=FormStartPosition.CenterParent;MinimumSize=new Size(970,680);
            var tools=Strip(ink,48);var title=LabelOf("ART STUDIO   /   06");title.ForeColor=Color.Turquoise;
            tools.Controls.AddRange(new Control[]{title,Btn("元に戻す",()=>Change(()=>d.Back(false))),Btn("やり直す",()=>Change(()=>d.Back(true))),
                Btn("編集前 / 編集後",()=>{if(running==null){compare=!compare;RefreshArt();}}),Btn("保存して終了",()=>{if(running==null)Guard6(()=>{d.Save();Saved=true;Close();});},true),Btn("破棄",Close)});
            var lower=new TableLayoutPanel{Dock=DockStyle.Bottom,Height=190,ColumnCount=3,RowCount=2,BackColor=paper};
            lower.RowStyles.Add(new RowStyle(SizeType.Absolute,28));lower.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            foreach(var s in new[]{"編集前","最良案","誤差  /  利用率  /  目的関数"}){lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));lower.Controls.Add(LabelOf(s));}
            lower.Controls.Add(before);lower.Controls.Add(best);lower.Controls.Add(curve);
            stats.Dock=DockStyle.Bottom;stats.AutoSize=false;stats.Height=56;stats.Padding=new Padding(8);stats.ForeColor=Color.White;stats.BackColor=accent;
            Controls.Add(art);Controls.Add(stats);Controls.Add(lower);Controls.Add(side);Controls.Add(tools);
            before.Image=d.Render();best.Image=new Bitmap(before.Image);
            hint.MaximumSize=new Size(378,64);
            Row(LabelOf("01   タイル選択   ドラッグで矩形  /  Ctrl で追加"));Row(hint);
            Row(Btn("原画像",Original),Btn("固定 / 解除",Lock),Btn("2 枚交換",Swap),Btn("候補を適用",Use,true));
            list.SelectedIndexChanged+=(s,e)=>PreviewMaterial();
            list.SmallImageList=thumbs;list.Columns.Add("素材・解像度",140);list.Columns.Add("差 / 部分",92);list.Columns.Add("回数・組・次",140);Row(list);
            Row(method,tint,Btn("補正を適用",Tint));
            Row(LabelOf("切抜 X・Y・倍率 %"));Row(x,y,zoom);Row(Btn("切抜を適用",Crop),weight,Btn("重要度を設定",Weight));
            Row(Btn("選択を再生成",()=>Start(true)),Btn("重要部を選択",Important));
            Row(LabelOf("02   AUTO OPTIMIZER"));Row(LabelOf("RMSE 増加許容 %"),tolerance7,LabelOf("最低種類"),minimum7);Row(Btn("4 観点の最良案を比較",Compare7,true));Row(preset,scope);Row(algorithm,Btn("改善開始",()=>Start(false),true));
            Row(Btn("一時停止 / 再開",()=>{if(running!=null)running.Pause=!running.Pause;}),Btn("中断",()=>{if(running!=null)running.Stop=true;}),Btn("最良案を適用",Accept,true));
            Row(LabelOf("試行数・秒数・改善なしで停止する回数"));Row(steps,seconds,stale);Row(LabelOf("品質・多様性・補正上限 %"));Row(fidelity,div,max);Row(LabelOf("乱数シード"),seed);
            Row(LabelOf("表示間隔 ms・履歴件数・履歴 MiB"));Row(interval,history,budget);
            preset.SelectedIndexChanged+=(s,e)=>{int j=preset.SelectedIndex;if(j<3){steps.Value=stale.Value=new[]{80,300,1000}[j];seconds.Value=new[]{5,20,60}[j];}};preset.SelectedIndex=1;
            art.Paint+=Paint6;art.MouseDown+=(s,e)=>start=At(e.Location);
            art.MouseUp+=(s,e)=>{int end=At(e.Location);if(start<0||end<0||running!=null)return;
                if((ModifierKeys&Keys.Control)==0)selected.Clear();if(list.SelectedItems.Count>0)Image6(art,d.Render());var a=d.M.Cells[start];var b=d.M.Cells[end];
                foreach(var c in d.M.Cells)if(c.Row>=Math.Min(a.Row,b.Row)&&c.Row<=Math.Max(a.Row,b.Row)&&c.Column>=Math.Min(a.Column,b.Column)&&c.Column<=Math.Max(a.Column,b.Column))selected.Add(c.Row*d.M.Columns+c.Column);
                first=start;Populate();art.Invalidate();};
            FormClosing+=(s,e)=>{if(running!=null){running.Stop=true;e.Cancel=true;}};
            FormClosed+=(s,e)=>{foreach(var p in new[]{before,art,best,curve})Image6(p,null);thumbs.Dispose();};
            RefreshArt();
        }
        void Row(params Control[] items){var r=Strip(paper,items.Max(c=>c.Height)+14);r.Dock=DockStyle.None;r.Width=387;r.Margin=Padding.Empty;r.Controls.AddRange(items);side.Controls.Add(r);}
        RectangleF Box(){float k=Math.Min(art.Width/(float)d.M.Columns,art.Height/(float)d.M.Rows);return new RectangleF((art.Width-k*d.M.Columns)/2,(art.Height-k*d.M.Rows)/2,k,k);}
        int At(Point p){var r=Box();int a=(int)Math.Floor((p.X-r.X)/r.Width),b=(int)Math.Floor((p.Y-r.Y)/r.Width);return a<0||a>=d.M.Columns||b<0||b>=d.M.Rows?-1:b*d.M.Columns+a;}
        void Paint6(object s,PaintEventArgs e){
            if(compare)return;var r=Box();
            for(int i=0;i<d.M.Cells.Count;i++){
                var c=d.M.Cells[i];float a=r.X+c.Column*r.Width,b=r.Y+c.Row*r.Height;
                if(c.Weight>1||selected.Contains(i)||hot==i)using(var pen=new Pen(hot==i?Color.Magenta:selected.Contains(i)?Color.Cyan:Color.Gold,2))e.Graphics.DrawRectangle(pen,a,b,r.Width,r.Height);
                if(c.Locked)e.Graphics.FillRectangle(Brushes.OrangeRed,a,b,9,9);
            }
        }
        void Populate(){
            var c=d.M.Cells[first];hint.Text=selected.Count+" 枚  "+c.MaterialId.Substring(0,8)+"   重要度 "+c.Weight+"  次 "+(c.NextWorkId??"なし");
            tint.Value=c.TintPercent;method.SelectedIndex=c.Effect;list.Items.Clear();thumbs.Images.Clear();
            foreach(var p in d.Candidates(first).Take(16)){
                using(var im=new Bitmap(p.Thumb))using(var small=new Bitmap(im,42,42)){var handle=thumbs.Handle;thumbs.Images.Add(small);}
                var item=new ListViewItem(p.Width+"×"+p.Height,list.Items.Count){Tag=p};
                item.SubItems.Add(Math.Sqrt(Engine.Difference(p.Average,c.TintRGB)/3d).ToString("F1")+" / "+Math.Sqrt(d.Diff(first,p.Detail)/48).ToString("F1"));
                item.SubItems.Add(d.M.Cells.Count(t=>t.MaterialId==p.Id)+"  "+p.Family.Substring(0,6)+(d.World.Targets.Contains(p.Id)?"  →":""));list.Items.Add(item);
            }
        }
        void PreviewMaterial(){
            if(running!=null||compare||art.Image==null||list.SelectedItems.Count==0)return;
            Guard6(()=>{
                var p=(Photo)list.SelectedItems[0].Tag;
                var c=d.Assign(first,p);var px=d.M.TilePixels;
                using(var g=Graphics.FromImage(art.Image))
                using(var tile=Images.Load(p,px,px,d.O,false,CancellationToken.None))
                using(var corrected=ArtColor.Tile(tile,c,d.O))g.DrawImageUnscaled(corrected,c.Column*px,c.Row*px);
                hint.Text="候補プレビュー（未適用） 次 "+(d.M.Cells[first].NextWorkId??"なし")+" → "+(c.NextWorkId??"なし");
                art.Invalidate();
            });
        }
        void Original(){if(running!=null)return;Guard6(()=>{var p=d.Pool[d.M.Cells[first].MaterialId];using(var f=new LabForm{Width=960,Height=720,Text=Path.GetFileName(p.Path)})using(var file=File.OpenRead(p.Path))using(var im=Images.Decode(file,new Photo())){var v=Picture6();v.Image=im;f.Controls.Add(v);f.ShowDialog(this);}});}
        void RefreshArt(){
            hot=-1;Image6(art,compare?new Bitmap(before.Image):d.Render());Populate();ShowStats(d.Metrics((Bitmap)art.Image),compare?"編集前":"編集中");
        }
        void ShowStats(double[] a,string line){
            stats.Text=line+"\r\n"+string.Format("RMSE {0:F2}   SSIM {1:F3}   使用 {2} 種   最大 {3} 回   補正 {4:F1}%   重要部 RMSE {5:F2}",a.Cast<object>().ToArray());
        }
        void Change(Action job){if(running!=null)return;Guard6(()=>{if(list.SelectedItems.Count>0)Image6(art,d.Render());d.History=(int)history.Value;d.Budget=(int)budget.Value;job();pending=null;compare=false;RefreshArt();});}
        void Edit(Func<int,Cell> map,bool locking=false){Change(()=>d.Apply(selected.ToDictionary(i=>i,map),locking));}
        void Lock(){Edit(i=>{var c=d.M.Cells[i].Copy();c.Locked=!c.Locked;return c;},true);}
        void Tint(){Edit(i=>{var c=d.M.Cells[i].Copy();c.Effect=method.SelectedIndex;c.TintPercent=(int)tint.Value;return c;});}
        void Crop(){Edit(i=>d.Crop(i,(int)x.Value,(int)y.Value,(int)zoom.Value));}
        void Weight(){Edit(i=>{var c=d.M.Cells[i].Copy();c.Weight=(int)weight.Value;return c;});}
        void Use(){if(list.SelectedItems.Count>0)Edit(i=>d.Assign(i,(Photo)list.SelectedItems[0].Tag));}
        void Swap(){if(selected.Count==2)Edit(i=>d.Assign(i,d.Pool[d.M.Cells[selected.First(j=>j!=i)].MaterialId]));}
        void Important(){if(running!=null)return;selected.Clear();for(int i=0;i<d.M.Cells.Count;i++)if(d.M.Cells[i].Weight>1)selected.Add(i);if(selected.Count>0)first=selected.First();Populate();art.Invalidate();}
        void Accept(){if(pending!=null)Change(()=>d.Apply(pending.Delta));}

        Bitmap live;
        readonly Dictionary<int,Cell> drawn=new Dictionary<int,Cell>();
        void Progress6(Studio.Run run){
            var b=live;
            using(var g=Graphics.FromImage(b)){
                foreach(var edit in run.Delta){
                    var c=edit.Value;
                    if(drawn.ContainsKey(edit.Key)&&drawn[edit.Key]==c)continue;
                    int px=d.M.TilePixels;var p=d.Pool[c.MaterialId];
                    using(var src=Images.Load(p,px,px,d.O,false,CancellationToken.None))
                    using(var tile=ArtColor.Get(p,src,c,d.O,px,CancellationToken.None))g.DrawImageUnscaled(tile,px*c.Column,px*c.Row);
                    drawn[edit.Key]=c;
                }
            }
            {
                var m=d.Metrics(b);
                Invoke(new Action(()=>{
                    Image6(best,new Bitmap(b));Image6(art,new Bitmap(b));hot=run.Changed;art.Invalidate();
                    ShowStats(m,string.Format("試行 {0}  成功 {1}   {2} ms   直近 {3:F0}   最良 {4:F0}   改善 {5:P2}",run.Tried,run.Accepted,run.Time,run.Last,run.Best,1-run.Best/Math.Max(1,run.Initial)));
                    trend.Add(new[]{m[0]/100,m[2]/d.Pool.Count,run.Best/Math.Max(1,run.Initial)});
                    if(trend.Count>240)trend.RemoveAt(0);
                    var graph=new Bitmap(280,148);using(var g=Graphics.FromImage(graph)){
                        g.Clear(ink);var pens=new[]{Pens.Orange,Pens.Cyan,Pens.White};
                        for(int j=0;j<3;j++){
                            double low=trend.Min(t=>t[j]),span=Math.Max(.00001,trend.Max(t=>t[j])-low);
                            int bottom=45+j*48;
                            for(int i=1;i<trend.Count;i++)
                                g.DrawLine(pens[j],(i-1)*270/trend.Count,bottom-(int)((trend[i-1][j]-low)/span*38),i*270/trend.Count,bottom-(int)((trend[i][j]-low)/span*38));
                        }
                    }
                    Image6(curve,graph);
                }));
            }
        }
        async void Start(bool regen){await Optimize(regen);}
        async Task Optimize(bool regen){
            if(running!=null)return;pending=null;trend.Clear();compare=false;
            var ids=Enumerable.Range(0,d.M.Cells.Count).Where(i=>regen||scope.SelectedIndex==1?selected.Contains(i):scope.SelectedIndex==0||d.M.Cells[i].Weight>1).ToArray();
            var run=running=new Studio.Run{Trials=(int)steps.Value,Seconds=(int)seconds.Value,Stale=(int)stale.Value,Seed=(int)seed.Value,Interval=(int)interval.Value,Limit=(int)max.Value,Quality=(int)fidelity.Value,Diversity=(int)div.Value,Method=algorithm.SelectedIndex};
            try{
                drawn.Clear();
                await Task.Run(()=>{using(live=d.Render())d.Improve(ids,run,Progress6,regen);});
                pending=run;hot=-1;Image6(art,d.Render());stats.Text=(regen?"再生成案":"改善案")+"  下段の案は未適用  /  "+stats.Text;
            }catch(Exception ex){MessageBox.Show(ex.Message);}
            finally{running=null;}
        }
        internal async Task Demo(){
            Shot6(this,"editor");
            for(int i=1;i<d.M.Cells.Count;i++){
                if(d.Fixed(i)||d.M.Cells[i].NextWorkId!=null)continue;
                bool done=false;
                foreach(var p in d.Candidates(i).Take(16)){
                    if(d.M.Cells[i].MaterialId==p.Id)continue;
                    try{d.Apply(new Dictionary<int,Cell>{{i,d.Assign(i,p)}});done=true;break;}catch{}
                }
                if(done){selected.Clear();selected.Add(i);first=i;break;}
            }
            RefreshArt();Shot6(this,"replace");method.SelectedIndex=2;tint.Value=45;Tint();zoom.Value=130;Crop();Shot6(this,"crop");
            Change(()=>d.Back(false));Shot6(this,"undo");Change(()=>d.Back(true));Shot6(this,"redo");
            for(int i=1;i<22;i++)selected.Add(i);Weight();await Optimize(true);Accept();Shot6(this,"region");
            preset.SelectedIndex=2;interval.Value=100;side.ScrollControlIntoView(preset);
            var job=Optimize(false);int frames=0;
            do{await Task.Delay(140);Shot6(this,"frame"+frames.ToString("D3"));frames++;}while(!job.IsCompleted&&frames<100);
            await job;Shot6(this,"optimizer");File.WriteAllText("evidence/v0.6/frames.txt",frames.ToString());
        }
    }
}
