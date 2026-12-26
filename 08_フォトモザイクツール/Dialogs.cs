using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

partial class MainWindow {
    Form Dialog(string title){return new Form{Text=title,Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(800,420),BackColor=paper,ForeColor=ink,Padding=new Padding(16)};}
    TextBox Info(string text){return new TextBox{ReadOnly=true,Text=text,Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,BorderStyle=BorderStyle.None};}
    void ShowText(string title,string text){using(var f=Dialog(title)){f.Controls.Add(Info(text));f.ShowDialog(this);}}
    void Detail(Photo a){
        using(var f=Dialog("素材詳細"))
        using(var image=new Bitmap(a.Thumb)){
            var box=Info(string.Format("{0}\r\n\r\n{1}   {2} × {3} px   {4:N0} bytes\r\n更新 UTC   {5}\r\nEXIF Orientation   {6}\r\n平均色   #{7:X6}    明るさ   {8:F1} / 255\r\n\r\nID  /  SHA-256\r\n{9}\r\n\r\n4 × 4\r\n{10}",
                a.Path,a.Format,a.Width,a.Height,a.Bytes,a.Modified,a.Orientation,a.Average,a.Brightness,a.Id,string.Join(" ",a.Detail.Select(c=>"#"+c.ToString("X6")))));
            f.Controls.Add(box);f.Controls.Add(new PictureBox{Image=image,Width=200,Dock=DockStyle.Left,SizeMode=PictureBoxSizeMode.Zoom});f.ShowDialog(this);
        }
    }
    void Library(){
        using(var f=Dialog("素材一覧   /   ダブルクリックで詳細")){
            var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};
            list.Items.AddRange(photos.Select(a=>a.Path).ToArray());
            list.DoubleClick+=(s,e)=>{if(list.SelectedIndex>=0)Detail(photos[list.SelectedIndex]);};
            f.Controls.Add(list);f.ShowDialog(this);
        }
    }
    string Metrics(){
        var o=Options();
        return "素材登録   "+photos.Count+" 枚\r\n"+analysis+"\r\n"+Lab.Memory()+"\r\n\r\n"+
            "出力   "+o.Columns*o.Pixels+" × "+o.Rows*o.Pixels+" px    "+output+"\r\n\r\n"+comparison+
            "\r\n\r\nRGB RMSE は各タイルを 4 × 4 に縮小した色の誤差です。小さいほど目標に近くなります。\r\n再利用率 = 1 − 使用素材の種類数 / タイル総数";
    }
    void DebugLab(){
        int amount=0;
        using(var f=Dialog("DEBUG LAB")){
            var strip=Strip(paper,60);strip.Dock=DockStyle.Bottom;
            strip.Controls.Add(Btn("方式 A / B を比較",()=>{amount=-1;f.Close();},true));
            strip.Controls.Add(Btn("作品管理",()=>{amount=-2;f.Close();}));
            strip.Controls.Add(LabelOf("人工画像を作成"));
            foreach(int n in new[]{100,500,1000})strip.Controls.Add(Btn(n+" 枚",()=>{amount=n;f.Close();}));
            f.Controls.Add(Info(Metrics()));f.Controls.Add(strip);f.ShowDialog(this);
        }
        if(amount==-2)Manage();
        if(amount==-1)Generate(true);
        if(amount>0)using(var d=new FolderBrowserDialog{Description="人工画像の保存先（新規サブフォルダを作成し、現在の素材と目標を入れ替えます）"})
            if(d.ShowDialog()==DialogResult.OK){
                string root=d.SelectedPath;
                Job("人工素材作成",async (ct,progress)=>{
                    var p=await Task.Run(()=>Lab.Create(root,amount,ct,progress));
                    await ReadBatch(p,true,ct,progress);
                });
            }
    }
    public void CaptureTest(Project p,Photo goal,List<Photo> input,Result res,string dir){
        SetOptions(p.Options);target=goal;photos=input;work=p.WorkId;Changed(false);
        view.Target=new Bitmap(goal.Path);view.Output=res;Display(2);state.Text=res.Report();
        selection.Text="左   目標画像      /      右   生成結果      •      白い境界線をドラッグして比較";
        PerformLayout();Refresh();
        using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(Point.Empty,Size));b.Save(Path.Combine(dir,"screen.png"),ImageFormat.Png);}
        Display(1);
        Animate();TickAnimation();Animate();if(timer.Enabled||view.Shown==0)throw new Exception("animation");
        Animate();if(!timer.Enabled)throw new Exception("resume");
        ResetAnimation();view.VerifyZoom();
    }
    async Task TestRestore(string dir){
        var ct=System.Threading.CancellationToken.None;
        var p=Disk.Read<Project>(Path.Combine(dir,"test.pml"));
        var resultLog=Path.Combine(dir,"results.txt");
        ClearPhotos();
        await ReadBatch(p,true,ct,v=>{});
        if(photos.Count!=1000||target==null||work!=p.WorkId||Options().Mode!=p.Options.Mode||errors.Count>0)throw new Exception("restore");
        File.AppendAllText(resultLog,"復元  "+analysis+"\r\n");
        using(var check=Engine.Make(target,photos,Options(),work,ct,v=>{}))
        using(var original=new Bitmap(Path.Combine(dir,"mode"+p.Options.Mode+".png"))){
            for(int y=0;y<original.Height;y+=13)for(int x=0;x<original.Width;x+=13)
                if(original.GetPixel(x,y)!=check.Canvas.GetPixel(x,y))throw new Exception("render mismatch");
        }
        p.Files=new[]{Path.Combine(dir,"test.pml"),p.Files[0],Path.Combine(dir,"unknown.img"),p.Files[1]};
        await ReadBatch(p,true,ct,v=>{});
        if(errors.Count!=1||photos.Count!=2)throw new Exception("skip");
        File.AppendAllText(resultLog,"混在  "+analysis+"\r\nGUI restore, regeneration sample pixels, zoom, animation, skip PASS\r\n");
    }
}
