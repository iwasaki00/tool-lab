using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;

partial class MainWindow {
    void OpenSample(int count){
        var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhotoMosaicLab","network-samples-v3",count.ToString());
        Job("人工作品セット",async (ct,progress)=>{
            var set=await System.Threading.Tasks.Task.Run(()=>Demo.SampleShelf(path,count,ct,(label,value)=>progress(value)));
            ct.ThrowIfCancellationRequested();
            using(var manager=new Manager(this,set)){
                manager.Text="PHOTO MOSAIC LAB   /   検証用 "+count+" 作品   /   通常の台帳とは別に保存";
                manager.ShowDialog(this);
                if(manager.Edit!=null)await ReadBatch(manager.Edit,true,ct,progress);
                else state.Text="検証用セットを保存しました";
            }
        });
    }
    partial class Manager {
        string lastExport="";
        void OpenNetwork(){
            if(!shelf.Works.Any(w=>w.Revision!=null&&shelf.Start==w.Id)){MessageBox.Show("生成済みの開始作品を指定してください。");return;}
            using(var network=new Network(shelf))network.ShowDialog(this);
            RefreshList();
        }
        void InspectWeb(){
            using(var dialog=new FolderBrowserDialog{Description="v0.3.0 の checksums.json を含む出力フォルダを指定してください"}){
                if(dialog.ShowDialog()!=DialogResult.OK)return;
                var root=dialog.SelectedPath;
                Run((ct,p)=>p(Publication.Verify(root),100));
            }
        }
        Publication AskMaterials(Dictionary<string,string> candidates,string[] titles){
            using(var f=host.Dialog("Web 出力   /   高精細素材の許可")){
                f.ClientSize=new Size(910,590);
                var keys=candidates.Keys.ToList();
                var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};
                foreach(var k in keys)list.Items.Add(candidates[k],false);
                var help=new TextBox{Dock=DockStyle.Top,Height=107,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text="公開する完成画像と作品名（"+titles.Length+" 件）\r\n"+string.Join(" / ",titles)+"\r\n\r\n個別の高精細素材はチェックしたものだけを再エンコードします。チェックなしの場合は完成画像のみです。元ファイルのパスは含めません。"};
                var row=Strip(paper,46);row.Dock=DockStyle.Bottom;
                var reuse=new CheckBox{Text="前回の素材を差分再利用",AutoSize=true,Margin=new Padding(5,10,0,0)};
                var estimate=LabelOf("");var baseBytes=shelf.Estimate();
                var choices=Strip(paper,42);choices.Dock=DockStyle.Top;
                choices.Controls.AddRange(new Control[]{Btn("すべて許可",()=>{for(int i=0;i<keys.Count;i++)list.SetItemChecked(i,true);}),
                    Btn("すべて解除",()=>{for(int i=0;i<keys.Count;i++)list.SetItemChecked(i,false);}),reuse,estimate});
                Action<int> update=n=>estimate.Text=string.Format("許可 {0} 件　概算 {1:F1} MiB",n,(baseBytes+300000L*n)/1048576d);
                list.ItemCheck+=(s,e)=>update(list.CheckedItems.Count+(e.NewValue==CheckState.Checked?1:-1));update(0);
                row.Controls.AddRange(new Control[]{Btn("許可範囲を確定して保存先を選択",()=>f.DialogResult=DialogResult.OK,true),Btn("中止",()=>f.Close()),LabelOf("差分は信頼できる v0.3.0 の既存フォルダから新規出力します。")});
                f.Controls.AddRange(new Control[]{list,choices,help,row});
                if(f.ShowDialog(this)!=DialogResult.OK)return null;
                var pub=new Publication{Allowed=new HashSet<string>(list.CheckedIndices.Cast<int>().Select(i=>keys[i]))};
                if(reuse.Checked){
                    using(var d=new FolderBrowserDialog{Description="差分元の Web 出力を指定（変更・削除しません）"}){
                        if(d.ShowDialog(this)!=DialogResult.OK)return null;pub.Previous=d.SelectedPath;
                    }
                }
                return pub;
            }
        }
        void Export(){
            var scope=Publication.Selected(shelf);
            if(!scope.Any(w=>w.Id==shelf.Start)){MessageBox.Show("Web 出力する作品をチェックし、生成済みの開始作品を含めてください。");return;}
            Run((ct,p)=>{
                p("対象素材を確認中…",0);
                var choices=Publication.Candidates(shelf,ct);
                string output=null;Publication pub=null;
                Invoke(new Action(()=>{
                    pub=AskMaterials(choices,scope.Select(w=>w.Name).ToArray());if(pub==null)return;
                    using(var d=new FolderBrowserDialog{Description="保存先を指定（新しいサブフォルダに出力）"}){
                        if(d.ShowDialog(this)!=DialogResult.OK)return;
                        output=Path.Combine(d.SelectedPath,"web-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                    }
                }));
                if(output==null){p("出力を取りやめました",0);return;}
                shelf.Export(output,Path.Combine(Application.StartupPath,"viewer"),false,ct,p,pub);
                lastExport=output+"\r\n総容量 "+shelf.ExportBytes.ToString("N0")+" bytes\r\n"+pub.Summary+"\r\n"+Publication.Verify(output)+"\r\n旧出力でのみ使用（削除なし）\r\n"+string.Join("\r\n",pub.Obsolete);
                p("Web 出力完了　"+output,100);
                Invoke(new Action(()=>host.ShowText("DEBUG LAB   /   Web 出力検証",lastExport)));
            });
        }
    }
    void NetworkCheck(string output){
        Images.Cache=Path.Combine(output,"cache");
        Action<Form,string> capture=(form,file)=>{
            form.Show();form.Refresh();form.PerformLayout();
            using(var b=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(b,new Rectangle(Point.Empty,form.Size));b.Save(Path.Combine(output,file),ImageFormat.Png);
            }
            form.Close();
        };
        var original=Demo.SampleShelf(Path.Combine(output,"fixture30"),30,CancellationToken.None,(s,v)=>{});
        using(var reopened=new Manager(this,Shelf.Open(original.Root)))capture(reopened,"samples.png");
        using(var mainImage=new Bitmap(Width,Height)){
            DrawToBitmap(mainImage,new Rectangle(Point.Empty,Size));mainImage.Save(Path.Combine(output,"windows.png"),ImageFormat.Png);
        }
        var plan=new Placement(original,true);
        plan.Plan("CIRCULATION",CancellationToken.None,(s,v)=>{});
        if(plan.After.Components!=1||plan.Changes.Count!=3)throw new Exception(plan.Report());
        using(var f=new Network(original,true)){f.PreviewPlan(plan);capture(f,"network.png");}
        using(var f=new Manager(this,File.Exists("lab/wt01/photos/catalog.json")?Shelf.Open("lab/wt01/photos"):original))capture(f,"manager.png");
        foreach(var w in original.Works)for(int i=0;i<plan.Original[w.Id].Cells.Count;i++)w.Overrides[i.ToString()]=plan.Original[w.Id].Cells[i].NextWorkId??"";
        var locked=new Placement(original,true);
        locked.Plan("CONNECT",CancellationToken.None,(s,v)=>{});
        if(locked.Changes.Count!=0||locked.After.Seen.Count!=27)throw new Exception("locked links");
        File.WriteAllText(Path.Combine(output,"constraints.txt"),"全固定テスト\r\n"+locked.Report());
    }
}
