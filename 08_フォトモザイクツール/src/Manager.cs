using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;

partial class MainWindow {
    static string ShelfRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhotoMosaicLab","works-v2");}}
    void Manage(){
        try{
            using(var manager=new Manager(this,Shelf.Open(ShelfRoot))){
                manager.ShowDialog(this);
                if(manager.Edit!=null)Job("作品復元",async(ct,progress)=>await ReadBatch(manager.Edit,true,ct,progress));
            }
        }catch(Exception ex){MessageBox.Show(ex.Message);}
    }
    partial class Manager:LabForm {
        MainWindow host;
        Shelf shelf;
        public Project Edit;
        ListView list=new ListView{Dock=DockStyle.Left,Width=300,View=View.LargeIcon,CheckBoxes=true,MultiSelect=false,HideSelection=false};
        PictureBox image=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=ink};
        PictureBox dest=new PictureBox{Dock=DockStyle.Right,Width=150,SizeMode=PictureBoxSizeMode.Zoom};
        TextBox name=new TextBox{Width=164},details=new TextBox{Dock=DockStyle.Top,Height=84,Multiline=true,ReadOnly=true,BackColor=paper,BorderStyle=BorderStyle.None};
        ComboBox links=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=240};
        Label message=LabelOf("チェックした作品だけを Web 出力します"),tile=LabelOf("画像をクリックしてリンクを編集");
        Button cancelButton;
        ProgressBar meter=new ProgressBar{Width=140,Height=22,Margin=new Padding(5)};
        FlowLayoutPanel bar1,bar2,linkBar;
        CancellationTokenSource source;
        Work selected;
        LayoutData map;
        int index=-1;
        bool refreshing;
        ImageList icons=new ImageList{ImageSize=new Size(86,64),ColorDepth=ColorDepth.Depth32Bit};
        List<Work> choices;
        public Manager(MainWindow owner,Shelf s){
            host=owner;shelf=s;Text="PHOTO MOSAIC LAB    /    作品管理・関連付け    0.5.0";
            Font=owner.Font;ClientSize=new Size(1230,825);MinimumSize=new Size(1050,630);StartPosition=FormStartPosition.CenterScreen;BackColor=paper;
            list.View=View.LargeIcon;list.LargeImageList=icons;
            list.SelectedIndexChanged+=(a,b)=>{if(!refreshing&&list.SelectedItems.Count>0)SelectWork((Work)list.SelectedItems[0].Tag);};
            list.ItemChecked+=(a,b)=>{if(!refreshing&&b.Item.Tag!=null&&source==null){((Work)b.Item.Tag).Publish=b.Item.Checked;Save();}};
            bar1=Strip(ink,47);bar2=Strip(Color.FromArgb(211,225,230),47);
            bar1.Controls.AddRange(new Control[]{Btn("現在の作品を追加",AddCurrent,true),Btn("一括作成",Pick,true),Btn("再開・失敗再試行",()=>Batch(s.Works,false)),Btn("再生成",()=>{if(selected!=null)Batch(new[]{selected},true);}),Btn("設定を開く",()=>{if(selected!=null){Edit=selected.Config;Close();}}),Btn("関連付け / DEBUG",Stats),Btn("Web 出力",Export,true)});
            bar2.Controls.AddRange(new Control[]{name,Btn("名前保存",Rename),Btn("複製",CopyWork),Btn("開始作品に指定",Start),Btn("登録削除",Remove),LabelOf("☑ Web 出力対象   /   ★ 開始作品")});
            bar2.Controls.Add(Btn("作品ネットワーク",OpenNetwork,true));
            bar2.Controls.Add(Btn("Web 検証",InspectWeb));
            var bottom=Strip(ink,46);bottom.Dock=DockStyle.Bottom;message.ForeColor=Color.White;
            cancelButton=Btn("キャンセル",()=>source.Cancel());cancelButton.Enabled=false;bottom.Controls.AddRange(new Control[]{cancelButton,meter,message});
            var info=new Panel{Dock=DockStyle.Top,Height=97,Padding=new Padding(12,7,0,0)};
            info.Controls.Add(details);info.Controls.Add(dest);
            linkBar=Strip(paper,50);linkBar.Dock=DockStyle.Bottom;
            linkBar.Controls.AddRange(new Control[]{links,Btn("リンク適用",Link,true),tile});
            links.SelectedIndexChanged+=(a,b)=>ShowDest();
            image.MouseClick+=(a,e)=>PickCell(e);
            var center=new Panel{Dock=DockStyle.Fill};center.Controls.AddRange(new Control[]{image,info,linkBar});
            Controls.AddRange(new Control[]{center,list,bar2,bar1,bottom});
            FormClosing+=(a,b)=>{if(source!=null){source.Cancel();b.Cancel=true;}};
            FormClosed+=(a,b)=>{SetImage(image,null);SetImage(dest,null);icons.Dispose();};
            RefreshList();
        }
        static void SetImage(PictureBox box,string path){
            if(box.Image!=null)box.Image.Dispose();box.Image=null;
            if(path!=null&&File.Exists(path))using(var b=new Bitmap(path))box.Image=new Bitmap(b);
        }
        void Save(){try{shelf.Save();}catch(Exception e){MessageBox.Show(e.Message);}}
        void RefreshList(){
            refreshing=true;list.BeginUpdate();list.Items.Clear();icons.Images.Clear();
            foreach(var w in shelf.Works){
                string path=shelf.FileOf(w,".thumb.jpg");
                using(var b=w.Revision!=null&&File.Exists(path)?new Bitmap(path):new Bitmap(86,64)){
                    icons.Images.Add(b);var handle=icons.Handle;
                }
                list.Items.Add(new ListViewItem((shelf.Start==w.Id?"★ ":"")+(w.Failure!=null?"失敗 ":w.Revision==null?"待機 ":"")+w.Name,icons.Images.Count-1){Tag=w,Checked=w.Publish});
            }
            list.EndUpdate();refreshing=false;
            if(list.Items.Count>0){
                var item=list.Items[Math.Max(0,shelf.Works.IndexOf(selected))];item.Selected=true;item.EnsureVisible();SelectWork((Work)item.Tag);
            }else SelectWork(null);
        }
        void SelectWork(Work w){
            selected=w;map=null;index=-1;name.Text=w==null?"":w.Name;tile.Text="画像をクリックしてリンクを編集";
            details.Text="";links.Items.Clear();SetImage(dest,null);SetImage(image,null);
            if(w==null)return;
            choices=shelf.Works.Where(v=>v.Revision!=null).ToList();
            links.Items.AddRange(new[]{"自動判定","リンクなし"});
            foreach(var v in choices)links.Items.Add(v.Name+"  /  "+v.Id.Substring(0,6));
            details.Text="作品 "+w.Id+"\r\n目標 "+w.TargetId+"\r\n"+w.Failure;
            if(w.Revision==null)return;
            try{
                int auto,broken;map=shelf.Linked(w,choices,out auto,out broken);
                int num=map.Cells.Count(c=>c.NextWorkId!=null);
                details.AppendText(string.Format("\r\n関連 {0} / {1}　自動 {2:P1}　未関連 {3}　切れ {4}",num,map.Cells.Count,auto/(double)map.Cells.Count,map.Cells.Count-num,broken));
                SetImage(image,shelf.FileOf(w,".jpg"));
            }catch(Exception ex){message.Text=ex.Message;}
        }
        void PickCell(MouseEventArgs e){
            if(map==null||image.Image==null)return;
            float f=Math.Min(image.Width/(float)image.Image.Width,image.Height/(float)image.Image.Height);
            float x=(e.X-image.Width/2)/(f*image.Image.Width)+.5f,y=(e.Y-image.Height/2)/(f*image.Image.Height)+.5f;
            if(x<0||x>=1||y<0||y>=1)return;
            index=(int)(y*map.Rows)*map.Columns+(int)(x*map.Columns);
            string key;links.SelectedIndex=!selected.Overrides.TryGetValue(index.ToString(),out key)?0:key==""?1:choices.FindIndex(w=>w.Id==key)+2;
            ShowDest();
        }
        void ShowDest(){
            if(index<0||links.SelectedIndex<0)return;
            Cell c=map.Cells[index];
            var target=links.SelectedIndex==0?choices.FirstOrDefault(a=>a.TargetId==c.MaterialId):links.SelectedIndex==1?null:choices[links.SelectedIndex-2];
            SetImage(dest,target==null?null:shelf.FileOf(target,".thumb.jpg"));
            tile.Text="#"+index+" → "+(target==null?"なし":target.Name+(target.TargetId!=c.MaterialId?"（異画像）":"（同画像）"));
        }
        void Link(){
            if(index<0||links.SelectedIndex<0)return;
            string k=index.ToString();
            if(links.SelectedIndex==0)selected.Overrides.Remove(k);
            else selected.Overrides[k]=links.SelectedIndex==1?"":choices[links.SelectedIndex-2].Id;
            Save();SelectWork(selected);message.Text="タイル "+k+" のリンクを保存しました";
        }
        void AddCurrent(){
            if(host.view.Output==null){MessageBox.Show("メイン画面でモザイクを生成してください。");return;}
            var p=host.Current();var result=host.view.Output;
            selected=shelf.Add(p,"作品 "+(shelf.Works.Count+1),host.target.Id);
            var w=selected;
            var clone=new Result{Canvas=(Bitmap)result.Canvas.Clone(),Map=Disk.Json().Deserialize<LayoutData>(Disk.Json().Serialize(result.Map))};
            Run((ct,progress)=>{using(clone)shelf.Commit(w,clone,ct);shelf.Save();progress("追加しました",100);});
        }
        void Rename(){if(selected!=null&&name.Text.Trim()!=""){selected.Name=name.Text.Trim();Save();RefreshList();}}
        void Start(){if(selected!=null){shelf.Start=selected.Id;Save();RefreshList();}}
        void CopyWork(){
            if(selected==null)return;
            var w=shelf.Add(selected.Config,selected.Name+" の複製",selected.TargetId);w.Revision=selected.Revision;
            w.Overrides=new Dictionary<string,string>(selected.Overrides);selected=w;Save();RefreshList();
        }
        void Remove(){
            if(selected==null)return;
            int count=0;
            foreach(var w in shelf.Works.Where(w=>w!=selected&&w.Revision!=null)){
                int a,b;count+=shelf.Linked(w,shelf.Works.Where(v=>v.Revision!=null).ToList(),out a,out b).Cells.Count(c=>c.NextWorkId==selected.Id);
            }
            if(MessageBox.Show("参照 "+count+" 件。削除でリンク切れや自動リンク先の変更が生じます。登録を削除しますか？","確認",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            shelf.Works.Remove(selected);
            if(shelf.Start==selected.Id)shelf.Start=shelf.Works.Select(w=>w.Id).FirstOrDefault();
            selected=null;Save();RefreshList();
        }
        void Pick(){
            if(host.photos.Count==0){MessageBox.Show("メイン画面で素材を登録してください。");return;}
            using(var f=host.Dialog("一括作成   /   メイン画面の設定を共通使用")){
                var bank=new ListBox{SelectionMode=SelectionMode.MultiExtended,Dock=DockStyle.Fill,HorizontalScrollbar=true};
                bank.Items.AddRange(host.photos.Select(a=>a.Path).ToArray());
                var tools=Strip(paper,48);var n=Num(1,host.photos.Count,Math.Min(10,host.photos.Count));
                tools.Controls.AddRange(new Control[]{LabelOf("生成数"),n,Btn("ランダム",()=>{
                    bank.ClearSelected();var rng=new Random();
                    foreach(int i in Enumerable.Range(0,host.photos.Count).OrderBy(j=>rng.Next()).Take((int)n.Value))bank.SetSelected(i,true);
                }),Btn("全選択",()=>{n.Value=bank.Items.Count;for(int i=0;i<bank.Items.Count;i++)bank.SetSelected(i,true);}),
                    Btn("選択分を生成",()=>f.DialogResult=DialogResult.OK,true)});
                f.Controls.Add(bank);f.Controls.Add(tools);
                if(f.ShowDialog()!=DialogResult.OK)return;
                var jobs=new List<Work>();var p=host.Current();
                foreach(int i in bank.SelectedIndices.Cast<int>().Take((int)n.Value)){
                    var a=host.photos[i];var existing=shelf.Works.FirstOrDefault(w=>w.TargetId==a.Id);
                    if(existing!=null){jobs.Add(existing);continue;}
                    p.Target=a.Path;p.WorkId=Guid.NewGuid().ToString("N");
                    jobs.Add(shelf.Add(p,"作品 "+(shelf.Works.Count+1),a.Id));
                }
                if(jobs.Count==0)return;
                selected=jobs[0];Save();Batch(jobs,false);
            }
        }
        void Batch(IEnumerable<Work> jobs,bool force){Run((ct,p)=>shelf.Batch(jobs,force,ct,p));}
        void Stats(){Run((ct,p)=>{
            var text=shelf.Stats();
            if(shelf.Works.Any(w=>w.Id==shelf.Start&&w.Revision!=null))
                text+="\r\n\r\n"+new Placement(shelf,false).Before.Summary();
            if(lastExport!="")text+="\r\n\r\n"+lastExport;
            Invoke(new Action(()=>host.ShowText("DEBUG LAB   /   作品リンク",text)));
        });}
        async void Run(Action<CancellationToken,Action<string,int>> job){
            if(source!=null)return;
            var current=source=new CancellationTokenSource();
            bar1.Enabled=bar2.Enabled=linkBar.Enabled=list.Enabled=image.Enabled=false;cancelButton.Enabled=true;
            meter.Value=0;message.Text="処理中…";
            try{
                await Task.Run(()=>job(current.Token,(s,v)=>BeginInvoke(new Action(()=>{if(source==current){message.Text=s;meter.Value=v;}}))));
            }catch(OperationCanceledException){message.Text="中断しました。再開ボタンで未完了分を処理できます。";}
            catch(Exception e){MessageBox.Show(e.Message);}
            finally{current.Dispose();source=null;bar1.Enabled=bar2.Enabled=linkBar.Enabled=list.Enabled=image.Enabled=true;cancelButton.Enabled=false;RefreshList();}
        }
    }
}
