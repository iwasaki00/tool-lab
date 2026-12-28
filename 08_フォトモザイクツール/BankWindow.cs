using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Diagnostics;

partial class MainWindow {
    async void ShowBank(){
        if(cancel!=null)return;
        Enabled=false;
        try{
            using(var db=await Task.Run(()=>new PhotoBank(PhotoBank.DefaultRoot)))
            using(var screen=new BankWindow(db)){Enabled=true;screen.ShowDialog(this);}
        }catch(Exception e){MessageBox.Show(e.Message);}
        finally{Enabled=true;}
    }
    sealed partial class BankWindow : Form {
        readonly PhotoBank bank;
        readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill};
        readonly TabPage library=new TabPage("  素材バンク  "),world=new TabPage("  AUTO WORLD  "),lab=new TabPage("  分布  /  DEBUG LAB  ");
        readonly DataGridView grid=new DataGridView{VirtualMode=true,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,Dock=DockStyle.Fill,RowHeadersVisible=false,BackgroundColor=paper,BorderStyle=BorderStyle.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=true};
        readonly Label line=LabelOf(""),summary=LabelOf("");
        readonly ProgressBar meter=new ProgressBar{Width=160,Height=20,Margin=new Padding(5,8,5,5)};
        readonly TextBox search=new TextBox{Width=162},tags=new TextBox{Width=232},details=TextArea();
        readonly Choice state=Pick("全状態","未使用","完全一致","画素一致","類似グループ","エラー","参照不能","使用不可","公開許可","未許可","除外中","使用済み","10回以上"),
          format=Pick("全形式","JPEG","PNG","BMP","GIF","TIFF","ICO","WebP","HEIC","HEIF","AVIF"),
          ratio=Pick("縦横比","縦長","横長","正方形"),light=Pick("明るさ","暗い","中間","明るい"),
          hue=Pick("全色","赤","黄","緑","水色","青","紫","無彩色");
        readonly ListBox roots=new ListBox{Width=310,Height=78,HorizontalScrollbar=true};
        readonly Dictionary<string,Image> thumbnails=new Dictionary<string,Image>();
        readonly Queue<string> lru=new Queue<string>();
        readonly HashSet<string> excludedPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int usable;
        readonly HashSet<string> loading=new HashSet<string>();
        readonly System.Windows.Forms.Timer delay=new System.Windows.Forms.Timer{Interval=240};
        List<BankRow> rows=new List<BankRow>();
        CancellationTokenSource run;
        Button stop;
        public string Record="";
        static TextBox TextArea(){return new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,BorderStyle=BorderStyle.FixedSingle};}
        static Choice Pick(params string[] values){return new Choice(values){Width=116,Height=29,TextAlign=ContentAlignment.MiddleLeft};}
        static FlowLayoutPanel Flow(params Control[] controls){
            var f=Strip(paper,46);f.Controls.AddRange(controls);f.AutoScroll=true;return f;
        }
        static void AddField(FlowLayoutPanel pane,string label,Control value){
            var f=Flow(LabelOf(label),value);f.Dock=DockStyle.None;f.Height=38;f.Width=440;f.Margin=Padding.Empty;pane.Controls.Add(f);
        }
        static int Hue(int rgb){
            var c=Color.FromArgb(rgb);return c.GetSaturation()<.17?6:(int)((c.GetHue()+30)/60)%6;
        }
        static int Tone(Photo p){return p.Brightness<85?0:p.Brightness<170?1:2;}
        public BankWindow(PhotoBank b){
            bank=b;Text="PHOTO MOSAIC LAB    /    INFINITE DISCOVERY WORLD    0.9.0";
            BackColor=paper;ForeColor=ink;Font=new Font("Yu Gothic UI",10);ClientSize=new Size(1260,818);
            MinimumSize=new Size(1080,710);StartPosition=FormStartPosition.CenterScreen;AllowDrop=true;
            var logo=LabelOf("PHOTO  /  BANK     08");logo.Font=new Font("Segoe UI",13,FontStyle.Bold);logo.ForeColor=Color.Turquoise;
            var top=Flow(logo,summary,Btn("CINEMA STUDIO",()=>{if(run==null)OpenCinema(this,bank,CurrentWorld);},true),Btn("類似・出典・容量管理",()=>{if(run==null)Admin6();}));top.BackColor=ink;summary.ForeColor=Color.White;
            stop=Btn("中断",()=>{if(run!=null)run.Cancel();});stop.Enabled=false;
            var footer=Flow(stop,meter,line);footer.Dock=DockStyle.Bottom;
            tabs.TabPages.AddRange(new[]{library,world,lab});
            Controls.AddRange(new Control[]{tabs,footer,top});
            var side=new FlowLayoutPanel{Dock=DockStyle.Right,Width=340,BackColor=paper,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(6)};
            details.Size=new Size(310,155);
            side.Controls.AddRange(new Control[]{LabelOf("登録元・除外先"),roots,Btn("選択した登録元・除外設定を外す",Unroot),LabelOf("画像情報"),details,LabelOf("タグ（複数選択に一括設定）"),tags});
            foreach(var r in new[]{Flow(Btn("タグ保存",()=>Edit(0),true),Btn("代表にする",()=>Edit(1)),Btn("優先解除",()=>Edit(2))),
              Flow(Btn("公開を許可",()=>Edit(3)),Btn("許可を取消",()=>Edit(4))),
              Flow(Btn("使用可",()=>Edit(5)),Btn("使用不可",()=>Edit(6)),Btn("登録解除",Forget)),
              Flow(Btn("個別再分析",()=>{var r=Selected().FirstOrDefault();if(r!=null)Scan(true,r);}),Btn("移動先を指定",Relink))}){
                r.Dock=DockStyle.None;r.Width=310;r.Margin=Padding.Empty;side.Controls.Add(r);
            }
            var tools=Flow(Btn("＋ フォルダ",()=>Register(false),true),Btn("＋ ファイル",Files),Btn("除外フォルダ",()=>Register(true)),Btn("差分更新・再開",()=>Scan(),true),Btn("再構築",()=>Scan(true)),Btn("エラー一覧",Errors),Btn("選択を目標に",ChooseTargets,true));
            var filter=Flow(LabelOf("検索"),search,state,format,ratio,light,hue,Btn("解除",()=>{search.Clear();foreach(var c in new[]{state,format,ratio,light,hue})c.SelectedIndex=0;}));
            library.Controls.AddRange(new Control[]{grid,side,filter,tools});
            grid.RowTemplate.Height=78;grid.ColumnHeadersHeight=34;grid.GridColor=Color.FromArgb(223,230,235);
            grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(247,250,252);
            grid.DefaultCellStyle.SelectionBackColor=accent;
            var image=new DataGridViewImageColumn{HeaderText="素材",Width=84,ImageLayout=DataGridViewImageCellLayout.Zoom};
            image.DefaultCellStyle.NullValue=null;grid.Columns.Add(image);
            string[] labels={"ファイル / タグ","形式","サイズ","平均色","使用","公開","判定"};
            int[] widths={200,68,110,82,60,65,151};
            for(int i=0;i<labels.Length;i++)grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=labels[i],Width=widths[i],SortMode=DataGridViewColumnSortMode.NotSortable});
            grid.Columns[1].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;grid.Columns[1].MinimumWidth=134;
            grid.Columns[1].DefaultCellStyle.WrapMode=DataGridViewTriState.True;
            grid.CellValueNeeded+=Cell;
            grid.CellFormatting+=(s,e)=>{if(e.ColumnIndex==4&&e.RowIndex>=0&&e.RowIndex<rows.Count&&rows[e.RowIndex].P!=null){
                var p=rows[e.RowIndex].P;e.CellStyle.BackColor=Color.FromArgb(unchecked((int)0xff000000)|p.Average);e.CellStyle.ForeColor=p.Brightness>130?ink:Color.White;
            }};
            grid.SelectionChanged+=(s,e)=>Describe();grid.CurrentCellChanged+=(s,e)=>Describe();
            grid.Scroll+=(s,e)=>Warm();
            foreach(var c in new[]{state,format,ratio,light,hue})c.SelectedIndexChanged+=(s,e)=>Filter();
            delay.Tick+=(s,e)=>{delay.Stop();if(run==null)Filter();};
            search.TextChanged+=(s,e)=>{delay.Stop();delay.Start();};
            DragEnter+=(s,e)=>{if(run==null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            DragDrop+=(s,e)=>{if(run!=null)return;AddSources((string[])e.Data.GetData(DataFormats.FileDrop));};
            FormClosing+=(s,e)=>{if(run!=null){run.Cancel();e.Cancel=true;}};
            FormClosed+=(s,e)=>{delay.Dispose();foreach(var t in thumbnails.Values)t.Dispose();};
            WorldUI();LabUI();MegaUI();RefreshData();Shown+=(s,e)=>Warm();
        }
        void Warm(){
            if(grid.RowCount==0||run!=null)return;
            int start=Math.Max(0,grid.FirstDisplayedScrollingRowIndex);
            for(int i=start;i<Math.Min(rows.Count,start+Math.Max(1,grid.Height/78+1));i++){
                var p=rows[i].P;if(p!=null&&!thumbnails.ContainsKey(p.Thumb))LoadThumb(p.Thumb);
            }
        }
        async void LoadThumb(string path){
            if(loading.Count>=18||!loading.Add(path))return;
            Image im=null;
            try{
                im=await Task.Run(()=>{using(var src=Image.FromFile(path))return new Bitmap(src,72,72);});
                if(IsDisposed||run!=null){im.Dispose();return;}
                while(lru.Count>=100){var k=lru.Dequeue();thumbnails[k].Dispose();thumbnails.Remove(k);}
                thumbnails[path]=im;lru.Enqueue(path);
            }catch{}finally{loading.Remove(path);}
            if(!IsDisposed&&im!=null)grid.InvalidateColumn(0);
        }
        void Cell(object sender,DataGridViewCellValueEventArgs e){
            if(e.RowIndex<0||e.RowIndex>=rows.Count)return;
            var r=rows[e.RowIndex];var p=r.P;var f=p==null?null:bank.Flags(p.Id);
            if(e.ColumnIndex==1){e.Value=Path.GetFileName(r.Path)+(f==null?"":"\n"+f.Tags);return;}
            if(e.ColumnIndex==7){e.Value=r.Missing?"参照不能":p==null?"エラー":!f.Enabled?"使用不可":(f.Preferred?"★ ":"")+(r.Copies>1?"一致 "+r.Copies+" ":"")+(r.Similar>1?"類似 "+r.Group.Substring(0,6):"");return;}
            if(p==null)return;
            switch(e.ColumnIndex){
                case 0:Image im;if(thumbnails.TryGetValue(p.Thumb,out im))e.Value=im;else LoadThumb(p.Thumb);break;
                case 2:e.Value=p.Format;break;
                case 3:e.Value=p.Width+"×"+p.Height;break;
                case 4:e.Value="#"+p.Average.ToString("X6");break;
                case 5:e.Value=f.Uses;break;
                case 6:e.Value=f.Allowed?"許可":"未許可";break;
            }
        }
        List<BankRow> Selected(){return grid.SelectedRows.Cast<DataGridViewRow>().Where(r=>r.Index>=0&&r.Index<rows.Count).OrderBy(r=>r.Index).Select(r=>rows[r.Index]).ToList();}
        void Describe(){
            int i=grid.CurrentCell==null?-1:grid.CurrentCell.RowIndex;
            if(i<0&&grid.SelectedRows.Count>0)i=grid.SelectedRows[0].Index;
            if(i<0||i>=rows.Count){details.Clear();tags.Clear();return;}
            var r=rows[i];var p=r.P;
            if(p==null){details.Text=r.Path+"\r\n"+r.Error;return;}
            var f=bank.Flags(p.Id);tags.Text=f.Tags;
            details.Text=string.Format("{0}\r\n{1:N0} bytes   EXIF {2}   分析 {3}\r\n明度 {4:F1}　対比 {5:F1}　輪郭 {6:F1}\r\n作成 {7}\r\n更新 {8}\r\n最終使用 {9}\r\n使用作品 {10}\r\nID / SHA-256  {11}\r\ndHash {12:X16}  pHash {13:X16}\r\n画素 {14}\r\n類似グループ {15}",r.Path,r.Bytes,p.Orientation,r.Version,p.Brightness,p.Contrast,p.Edge,r.Created,r.Modified,f.Last,string.Join(", ",f.Works.Keys),p.Id,p.DHash,p.PHash,p.PixelHash,r.Group);
        }
        void Filter(){
            if(run!=null)return;
            var query=search.Text.Trim();int st=state.SelectedIndex;
            var pixels=st==3?new HashSet<string>(bank.Rows.Values.Where(r=>r.P!=null).GroupBy(r=>r.P.PixelHash).Where(g=>g.Select(r=>r.P.Id).Distinct().Count()>1).Select(g=>g.Key)):null;
            grid.RowCount=0;
            rows=bank.Rows.Values.Where(r=>{
                if(excludedPaths.Contains(r.Path)!=(st==10))return false;
                var p=r.P;var f=p==null?null:bank.Flags(p.Id);
                if(query!=""&&(r.Path+" "+(f==null?"":f.Tags+" "+p.Id)).IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)return false;
                if(st==5)return r.Error!=null;if(st==6)return r.Missing;
                if(p==null)return st==0||st==10;
                if(format.SelectedIndex>0&&p.Format!=format.Value||light.SelectedIndex>0&&Tone(p)!=light.SelectedIndex-1||hue.SelectedIndex>0&&Hue(p.Average)!=hue.SelectedIndex-1)return false;
                var size=p.Oriented();if(ratio.SelectedIndex>0&&ratio.SelectedIndex!=(size.Width==size.Height?3:size.Width>size.Height?2:1))return false;
                switch(st){case 1:return f.Uses==0;case 2:return r.Copies>1;case 3:return pixels.Contains(p.PixelHash);case 4:return r.Similar>1;case 7:return !f.Enabled;case 8:return f.Allowed;case 9:return !f.Allowed;case 11:return f.Uses>0;case 12:return f.Uses>=10;}
                return true;
            }).OrderBy(r=>st==4?r.Group:st==2?r.P.Id:st==3?r.P.PixelHash:r.Path,StringComparer.OrdinalIgnoreCase).ToList();
            grid.RowCount=rows.Count;grid.ClearSelection();grid.Invalidate();Describe();if(IsHandleCreated)BeginInvoke(new Action(Warm));
            summary.Text="表示 "+rows.Count.ToString("N0")+" 件　／　登録 "+bank.Rows.Count.ToString("N0")+" 件　　利用可能 "+usable.ToString("N0")+" 種";
        }
        void RefreshData(){
            excludedPaths.Clear();foreach(var path in bank.Rows.Keys)if(bank.Excluded(path))excludedPaths.Add(path);
            usable=bank.Rows.Values.Where(r=>!excludedPaths.Contains(r.Path)&&!r.Missing&&r.P!=null&&bank.Flags(r.P.Id).Enabled).Select(r=>r.P.Id).Distinct().Count();
            roots.BeginUpdate();roots.Items.Clear();foreach(var pair in bank.Roots)roots.Items.Add((pair.Value?"除外　":"登録　")+pair.Key);
            roots.EndUpdate();Filter();ReloadWorlds();Plot();
        }
        async Task Job5(Action<CancellationToken,Action<string,int>> job){
            if(run!=null)return;
            run=new CancellationTokenSource();var token=run.Token;
            tabs.Enabled=false;stop.Enabled=true;foreach(var im in thumbnails.Values)im.Dispose();thumbnails.Clear();lru.Clear();meter.Value=0;line.Text="処理中";grid.RowCount=0;
            var sw=Stopwatch.StartNew();
            Action<string,int> update=(s,n)=>BeginInvoke(new Action(()=>{if(run!=null&&run.Token==token){line.Text=s;meter.Value=Math.Min(100,Math.Max(0,n));}}));
            try{
                await Task.Run(()=>job(token,update));
                if(line.Text=="処理中")line.Text="完了";
                Record+=string.Format("{0:T}　{1}　{2:N0} ms　登録 {3} 件\r\n",DateTime.Now,line.Text,sw.ElapsedMilliseconds,bank.Rows.Count);
                using(var proc=Process.GetCurrentProcess())Record+=string.Format("  プロセス最大 {0:F1} MiB\r\n",proc.PeakWorkingSet64/1048576d);
                meter.Value=100;
            }catch(OperationCanceledException){line.Text="中断しました。差分更新・再開で続けられます。";}
            catch(Exception ex){line.Text=ex.Message;MessageBox.Show(this,ex.Message,"処理を完了できませんでした");}
            finally{run.Dispose();run=null;stop.Enabled=false;tabs.Enabled=true;RefreshData();}
        }
        void Scan(bool force=false,BankRow only=null){
            if(force&&only==null&&MessageBox.Show("全件を再分析し、新しいキャッシュを作成しますか？","再構築",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            StartScan(force,only);
        }
        async void StartScan(bool force,BankRow only){await Job5((ct,p)=>bank.Scan(ct,p,force,only==null?null:only.Path));}
        void Register(bool skip){
            using(var d=new FolderBrowserDialog())if(d.ShowDialog(this)==DialogResult.OK){bank.Register(d.SelectedPath,skip);Scan();}
        }
        async void AddSources(string[] files){
            await Job5((ct,update)=>{
                bank.Db.Run("BEGIN IMMEDIATE");
                try{foreach(string file in files){ct.ThrowIfCancellationRequested();bank.Register(file,false);}}
                finally{bank.Db.Run("COMMIT");}
                bank.Scan(ct,update);
            });
        }
        void Files(){
            using(var d=new OpenFileDialog{Multiselect=true})if(d.ShowDialog(this)==DialogResult.OK){AddSources(d.FileNames);}
        }
        void Unroot(){
            if(roots.SelectedIndex<0)return;
            var path=bank.Roots.Keys.ElementAt(roots.SelectedIndex);
            if(!bank.Roots[path])bank.Register(path,true);
            else{bank.Roots.Remove(path);bank.Db.Remove("root",path);}
            RefreshData();
        }
        async void Relink(){
            var r=Selected().FirstOrDefault();if(r==null||r.P==null)return;
            using(var d=new OpenFileDialog())if(d.ShowDialog(this)==DialogResult.OK){
                string path=d.FileName;
                await Job5((ct,p)=>{
                    using(var f=File.OpenRead(path))if(Images.Digest(f,ct)!=r.P.Id)throw new Exception("元画像と内容が一致しません。");
                    bank.Register(path,false);bank.Scan(ct,p,true,path);
                });
            }
        }
        void Errors(){MessageBox.Show(this,string.Join("\r\n",bank.Rows.Values.Where(r=>r.Error!=null||r.Missing).Select(r=>r.Path+"  "+(r.Error??"参照不能")).Concat(bank.Issues).Distinct().Take(30))+"\r\n全件は状態フィルターで表示できます。");}
        async void Forget(){
            var a=Selected();if(a.Count==0||MessageBox.Show(a.Count+" 件の登録を解除し、次回スキャンから除外します。元画像は残ります。","登録解除",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            await Job5((ct,p)=>{
                bank.Db.Run("BEGIN IMMEDIATE");
                try{foreach(var r in a){ct.ThrowIfCancellationRequested();bank.Forget(r.Path);}}
                finally{bank.Db.Run("COMMIT");bank.Groups();}
                p(a.Count+" 件の登録を解除しました",100);
            });
        }
        async void Edit(int action){
            var list=Selected().Where(r=>r.P!=null).Select(r=>r.P.Id).Distinct().ToArray();if(list.Length==0)return;
            if(action==3&&MessageBox.Show(this,list.Length+" 種の同一内容の画像に Web 出力を許可しますか？ 高精細画像も対象です。","公開範囲",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            string text=tags.Text;
            await Job5((ct,progress)=>{
                bank.Db.Run("BEGIN IMMEDIATE");
                try{
                    foreach(var id in list){
                        ct.ThrowIfCancellationRequested();var f=bank.Flags(id);
                        if(action==0)f.Tags=text;
                        if(action==1||action==2)f.Preferred=action==1;
                        if(action==3||action==4)f.Allowed=action==3;
                        if(action==5||action==6)f.Enabled=action==5;
                        bank.SaveInfo(id);
                    }
                }finally{bank.Db.Run("COMMIT");bank.Groups();}
                progress(list.Length+" 種の設定を保存",100);
            });
            if(action==4)Guard6(()=>{using(var f=new Form{Width=860,Height=500,Text="許可取消の影響　既存の出力は削除されません"}){var a=TextArea();a.Dock=DockStyle.Fill;a.Text=BankAdmin.History(bank,list);f.Controls.Add(a);f.ShowDialog(this);}});
        }
    }
}
