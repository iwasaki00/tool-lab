using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;

partial class MainWindow {
    static void AssertZoom(bool pass,string title){
        if(!pass)throw new Exception(title);
    }
    void ZoomChecks(string root,string output){
        string log=Path.Combine(output,"desktop.txt");
        Images.Cache=Path.Combine(root,"cache");
        var s=Shelf.Open(Path.Combine(root,"private10"));
        AssertZoom(s.Works.Count==10,"open");
        using(var f=new Manager(this,s)){
            f.Show();f.Refresh();
            using(var b=new Bitmap(f.Width,f.Height)){
                f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save(Path.Combine(output,"windows.png"),ImageFormat.Png);
            }
            f.Close();
        }
        int a,bad;var w=s.Works[0];
        var m=s.Linked(w,s.Works,out a,out bad);AssertZoom(a==192&&bad==0,"auto");
        var other=s.Works.First(v=>v.TargetId!=m.Cells[0].MaterialId);
        w.Overrides["0"]=other.Id;
        AssertZoom(s.Linked(w,s.Works,out a,out bad).Cells[0].NextWorkId==other.Id,"manual");
        AssertZoom(s.Linked(w,s.Works.Where(v=>v!=other).ToList(),out a,out bad).Cells[0].NextWorkId==null&&bad==1,"broken");
        w.Overrides.Clear();
        File.WriteAllText(log,"load / automatic / manual / broken PASS\r\n");
        var checks=Shelf.Open(Path.Combine(output,"private-"+Guid.NewGuid().ToString("N")));
        foreach(var t in s.Works.Take(3))checks.Add(t.Config,t.Name,t.TargetId);
        var ct=CancellationToken.None;
        using(var cancel=new CancellationTokenSource()){
            try{checks.Batch(checks.Works,false,cancel.Token,(t,v)=>{if(checks.Works[0].Revision!=null)cancel.Cancel();});}catch(OperationCanceledException){}
        }
        string rev=checks.Works[0].Revision;
        checks=Shelf.Open(checks.Root);
        AssertZoom(rev!=null&&checks.Works[1].Revision==null,"cancel");
        string targetPath=checks.Works[1].Config.Target;checks.Works[1].Config.Target="missing.test";
        checks.Batch(checks.Works,false,ct,(t,v)=>{});
        AssertZoom(checks.Works[1].Failure!=null&&checks.Works[2].Revision!=null,"skip failure");
        checks.Works[1].Config.Target=targetPath;checks.Batch(checks.Works,false,ct,(t,v)=>{});
        AssertZoom(checks.Works.All(t=>t.Revision!=null)&&checks.Works[0].Revision==rev,"resume");
        checks.Works[0].Publish=true;
        var pub=Path.Combine(checks.Root,"public");
        checks.Export(pub,Path.Combine(Application.StartupPath,"viewer"),false,ct,(t,v)=>{});
        AssertZoom(Directory.GetFiles(pub,"*.jpg").Length==2,"selected only");
        foreach(string f in Directory.GetFiles(pub,"*.json")){
            string json=File.ReadAllText(f);
            AssertZoom(!json.Contains(":\\")&&!json.Contains("GPS")&&!json.Contains("Exif")&&!json.Contains(checks.Works[1].Id),"privacy");
        }
        foreach(string f in Directory.GetFiles(pub,"*.jpg"))using(var im=new Bitmap(f))AssertZoom(!im.PropertyIdList.Contains(274)&&!im.PropertyIdList.Contains(34853),"metadata");
        File.AppendAllText(log,"cancel / resume / skip / retry / selected export / privacy PASS\r\n");
        var old=Disk.Read<LayoutData>("samples/layout.json");
        AssertZoom(old.Cells.Count==1200&&old.SchemaVersion=="1.0","legacy layout");
        var prior=Disk.Read<Project>("lab/run-20261226-081644-180/test.pml");
        prior.Options.Validate();AssertZoom(prior.Files.Length==1000&&prior.Options.Mode==2,"legacy pml");
        File.AppendAllText(log,"v0.1 layout and project read PASS\r\n");
    }
}
